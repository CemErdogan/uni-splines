using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [ExecuteAlways]
    [AddComponentMenu("UniSplines/Spline Node")]
    public sealed class SplineNode : MonoBehaviour
    {
        const float MinScale = 1e-6f;

        [Serializable]
        public struct Connection
        {
            public SplineContainer Spline;
            public int PointIndex;
            public bool InvertTangents;
            internal quaternion FrameRotation;
            internal float FrameScale;
        }

        [SerializeField] List<Connection> _connections = new List<Connection>();
        [SerializeField] NodeType _type = NodeType.Smooth;
        [SerializeField] bool _transformNormals = true;
        [SerializeField] bool _transformSize = true;
        [SerializeField] bool _transformTangents = true;

        Transform _transform;
        float4x4 _appliedMatrix;
        quaternion _appliedRotation = quaternion.identity;
        float _appliedScale = 1f;
        bool _syncing;
        bool _enabled;

        [NonSerialized] internal int SystemIndex = -1;

#if UNITY_EDITOR
        internal int TickCount;
#endif

        public NodeType Type
        {
            get => _type;
            set
            {
                if (_type == value) return;
                _type = value;
                if (value == NodeType.Smooth && _connections.Count > 1) Propagate(0);
            }
        }

        public bool TransformNormals
        {
            get => _transformNormals;
            set => _transformNormals = value;
        }

        public bool TransformSize
        {
            get => _transformSize;
            set => _transformSize = value;
        }

        public bool TransformTangents
        {
            get => _transformTangents;
            set => _transformTangents = value;
        }

        public int ConnectionCount => _connections.Count;

        public Connection GetConnection(int index)
        {
            return (uint)index < (uint)_connections.Count ? _connections[index] : default;
        }

        public void GetConnections(List<Connection> results)
        {
            if (results == null) return;
            results.Clear();
            for (var i = 0; i < _connections.Count; i++) results.Add(_connections[i]);
        }

        public bool HasConnection(SplineContainer spline, int pointIndex)
        {
            return IndexOf(spline, pointIndex) >= 0;
        }

        public void AddConnection(SplineContainer spline, int pointIndex, bool invertTangents = false)
        {
            if (spline == null || (uint)pointIndex >= (uint)spline.PointCount || HasConnection(spline, pointIndex)) return;
            var previous = spline.GetNode(pointIndex);
            if (previous != null) previous.RemoveConnection(spline, pointIndex);
            _connections.Add(new Connection { Spline = spline, PointIndex = pointIndex, InvertTangents = invertTangents });
            spline.AttachNode(this);
            Capture(_connections.Count - 1);
            Snap(_connections.Count - 1);
        }

        public void RemoveConnection(SplineContainer spline, int pointIndex)
        {
            RemoveConnection(IndexOf(spline, pointIndex));
        }

        public void RemoveConnection(int index)
        {
            if ((uint)index >= (uint)_connections.Count) return;
            var spline = _connections[index].Spline;
            _connections.RemoveAt(index);
            if (!ReferenceEquals(spline, null) && !ConnectsTo(spline)) spline.DetachNode(this);
        }

        void OnEnable()
        {
            _enabled = true;
            var nodeTransform = CachedTransform;
            _appliedRotation = nodeTransform.rotation;
            _appliedScale = MeanScale(nodeTransform.lossyScale);
            _appliedMatrix = default;
            for (var i = _connections.Count - 1; i >= 0; i--)
            {
                var connection = _connections[i];
                if (connection.Spline == null) continue;
                var owner = connection.Spline.GetNode(connection.PointIndex);
                if (owner != null && owner != this)
                {
                    _connections.RemoveAt(i);
                    continue;
                }
                connection.Spline.AttachNode(this);
                Capture(i);
            }
            SplineSystem.AddNode(this);
        }

        void OnDisable()
        {
            _enabled = false;
            SplineSystem.RemoveNode(this);
        }

        void OnDestroy()
        {
            for (var i = 0; i < _connections.Count; i++)
            {
                var spline = _connections[i].Spline;
                if (spline != null) spline.DetachNode(this);
            }
        }

        Transform CachedTransform => ReferenceEquals(_transform, null) ? _transform = transform : _transform;

        internal void Tick(UpdateMode phase)
        {
            if (!TicksIn(phase)) return;
#if UNITY_EDITOR
            TickCount++;
#endif
            float4x4 matrix = CachedTransform.localToWorldMatrix;
            if (SplineMath.Same(matrix, _appliedMatrix)) return;
            var nodeTransform = CachedTransform;
            float3 position = nodeTransform.position;
            quaternion rotation = nodeTransform.rotation;
            var scale = MeanScale(nodeTransform.lossyScale);
            var delta = math.mul(rotation, math.inverse(_appliedRotation));
            var ratio = _appliedScale > MinScale ? scale / _appliedScale : 1f;
            _syncing = true;
            for (var i = 0; i < _connections.Count; i++)
            {
                var connection = _connections[i];
                var spline = connection.Spline;
                if (ReferenceEquals(spline, null)) continue;
                Frame(spline, out var frame, out var frameScale);
                var turn = delta;
                var grow = ratio;
                if (connection.FrameScale > MinScale)
                {
                    turn = math.mul(delta, math.mul(connection.FrameRotation, math.inverse(frame)));
                    if (frameScale > MinScale) grow *= connection.FrameScale / frameScale;
                }
                connection.FrameRotation = frame;
                connection.FrameScale = frameScale;
                _connections[i] = connection;
                var point = spline.GetPoint(connection.PointIndex);
                point.Position = position;
                if (_transformNormals) point.Normal = math.mul(turn, point.Normal);
                if (_transformTangents)
                {
                    point.TangentIn = math.mul(turn, point.TangentIn);
                    point.TangentOut = math.mul(turn, point.TangentOut);
                }
                if (_transformSize) point.Size *= grow;
                spline.SetPoint(connection.PointIndex, point);
            }
            _syncing = false;
            _appliedMatrix = matrix;
            _appliedRotation = rotation;
            _appliedScale = scale;
        }

        bool TicksIn(UpdateMode phase)
        {
            if (phase == UpdateMode.Update || phase == UpdateMode.All) return true;
            for (var i = 0; i < _connections.Count; i++)
            {
                var spline = _connections[i].Spline;
                if (!ReferenceEquals(spline, null) && (spline.UpdateMode == phase || spline.UpdateMode == UpdateMode.All)) return true;
            }
            return false;
        }

        internal void PointChanged(SplineContainer spline, int pointIndex)
        {
            if (_syncing || !_enabled) return;
            var source = IndexOf(spline, pointIndex);
            if (source < 0) return;
            Propagate(source);
        }

        void Propagate(int source)
        {
            var origin = _connections[source];
            if (ReferenceEquals(origin.Spline, null)) return;
            var point = origin.Spline.GetPoint(origin.PointIndex);
            var nodeTransform = CachedTransform;
            var pending = Turned(nodeTransform);
            if (pending && origin.FrameScale > MinScale)
            {
                Frame(origin.Spline, out var frame, out var frameScale);
                _appliedRotation = math.mul(frame, math.mul(math.inverse(origin.FrameRotation), _appliedRotation));
                _appliedScale *= frameScale / origin.FrameScale;
            }
            _syncing = true;
            if (math.any((float3)nodeTransform.position != point.Position)) nodeTransform.position = point.Position;
            for (var i = 0; i < _connections.Count; i++)
            {
                if (i != source) Apply(_connections[i], point, origin.InvertTangents);
            }
            _syncing = false;
            for (var i = 0; i < _connections.Count; i++) Capture(i);
            if (!pending) _appliedMatrix = nodeTransform.localToWorldMatrix;
        }

        bool Turned(Transform nodeTransform)
        {
            var rotation = (quaternion)nodeTransform.rotation;
            return !math.all(rotation.value == _appliedRotation.value) || MeanScale(nodeTransform.lossyScale) != _appliedScale;
        }

        void Capture(int index)
        {
            var connection = _connections[index];
            if (ReferenceEquals(connection.Spline, null)) return;
            Frame(connection.Spline, out connection.FrameRotation, out connection.FrameScale);
            _connections[index] = connection;
        }

        static void Frame(SplineContainer spline, out quaternion rotation, out float scale)
        {
            if (spline.Space == SplineSpace.World)
            {
                rotation = quaternion.identity;
                scale = 1f;
                return;
            }
            var frame = spline.CachedTransform;
            rotation = frame.rotation;
            scale = MeanScale(frame.lossyScale);
        }

        void Snap(int index)
        {
            var connection = _connections[index];
            var point = connection.Spline.GetPoint(connection.PointIndex);
            point.Position = CachedTransform.position;
            _syncing = true;
            connection.Spline.SetPoint(connection.PointIndex, point);
            _syncing = false;
            if (_type == NodeType.Smooth && _connections.Count > 1) Propagate(0);
        }

        void Apply(in Connection target, in ControlPoint source, bool sourceInverted)
        {
            var spline = target.Spline;
            if (ReferenceEquals(spline, null)) return;
            var point = spline.GetPoint(target.PointIndex);
            point.Position = source.Position;
            if (_type == NodeType.Smooth)
            {
                var swap = sourceInverted != target.InvertTangents;
                point.Size = source.Size;
                point.Color = source.Color;
                point.Normal = source.Normal;
                point.Mode = source.Mode;
                point.TangentIn = swap ? source.TangentOut : source.TangentIn;
                point.TangentOut = swap ? source.TangentIn : source.TangentOut;
            }
            spline.SetPoint(target.PointIndex, point);
        }

        internal void ShiftConnections(SplineContainer spline, int from, int delta)
        {
            for (var i = 0; i < _connections.Count; i++)
            {
                var connection = _connections[i];
                if (!ReferenceEquals(connection.Spline, spline) || connection.PointIndex < from) continue;
                connection.PointIndex += delta;
                _connections[i] = connection;
            }
        }

        internal void RemapConnections(SplineContainer spline, int count, int offset, bool reversed)
        {
            if (count <= 0) return;
            for (var i = 0; i < _connections.Count; i++)
            {
                var connection = _connections[i];
                if (!ReferenceEquals(connection.Spline, spline)) continue;
                if (reversed)
                {
                    connection.PointIndex = count - 1 - connection.PointIndex;
                    connection.InvertTangents = !connection.InvertTangents;
                }
                else
                {
                    connection.PointIndex = SplineMath.Wrap(connection.PointIndex - offset, count);
                }
                _connections[i] = connection;
            }
        }

        internal void MoveConnections(SplineContainer from, int after, SplineContainer to)
        {
            for (var i = _connections.Count - 1; i >= 0; i--)
            {
                var connection = _connections[i];
                if (!ReferenceEquals(connection.Spline, from) || connection.PointIndex <= after) continue;
                connection.PointIndex -= after;
                if (!ReferenceEquals(to.GetNode(connection.PointIndex), null))
                {
                    RemoveConnection(i);
                    continue;
                }
                connection.Spline = to;
                _connections[i] = connection;
                to.AttachNode(this);
                Capture(i);
            }
            if (!ConnectsTo(from)) from.DetachNode(this);
        }

        internal void TrimConnections(SplineContainer spline, int count)
        {
            for (var i = _connections.Count - 1; i >= 0; i--)
            {
                var connection = _connections[i];
                if (ReferenceEquals(connection.Spline, spline) && connection.PointIndex >= count) RemoveConnection(i);
            }
        }

        internal void ForgetSpline(SplineContainer spline)
        {
            for (var i = _connections.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(_connections[i].Spline, spline)) _connections.RemoveAt(i);
            }
        }

        internal bool ConnectsTo(SplineContainer spline)
        {
            for (var i = 0; i < _connections.Count; i++)
            {
                if (ReferenceEquals(_connections[i].Spline, spline)) return true;
            }
            return false;
        }

        int IndexOf(SplineContainer spline, int pointIndex)
        {
            for (var i = 0; i < _connections.Count; i++)
            {
                if (ReferenceEquals(_connections[i].Spline, spline) && _connections[i].PointIndex == pointIndex) return i;
            }
            return -1;
        }

        static float MeanScale(Vector3 scale)
        {
            return (math.abs(scale.x) + math.abs(scale.y) + math.abs(scale.z)) / 3f;
        }
    }
}
