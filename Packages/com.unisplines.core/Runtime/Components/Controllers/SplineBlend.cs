using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SplineContainer))]
    [AddComponentMenu("UniSplines/Spline Blend")]
    public sealed unsafe partial class SplineBlend : MonoBehaviour
    {
        [SerializeField] List<MorphChannel> _channels = new List<MorphChannel>();

        readonly List<int> _slots = new List<int>();
        SplineContainer _container;
        NativeList<ControlPoint> _packed;
        NativeList<float> _weights;
        NativeList<int> _modes;
        NativeList<ControlPoint> _output;
        NativeList<float> _appliedWeights;
        NativeList<int> _appliedModes;
        int _pointCount;
        bool _packDirty = true;
        bool _blendDirty;
        bool _validated;

        [NonSerialized] internal int SystemIndex = -1;
#if UNITY_EDITOR
        internal int ApplyCount;
#endif

        public int ChannelCount => _channels.Count;

        public SplineContainer Spline => ReferenceEquals(_container, null) ? _container = GetComponent<SplineContainer>() : _container;

        public int AddChannel(string name)
        {
            var channel = new MorphChannel(name);
            channel.Points = Capture(null);
            _channels.Add(channel);
            _packDirty = true;
            return _channels.Count - 1;
        }

        public void RecordChannel(int index)
        {
            if ((uint)index >= (uint)_channels.Count) return;
            var channel = _channels[index];
            channel.Points = Capture(channel.Points);
            _packDirty = true;
        }

        public void RemoveChannel(int index)
        {
            if ((uint)index >= (uint)_channels.Count) return;
            _channels.RemoveAt(index);
            _packDirty = true;
            _blendDirty = true;
        }

        public string GetChannelName(int index)
        {
            return (uint)index < (uint)_channels.Count ? _channels[index].Name : null;
        }

        public void SetChannelName(int index, string name)
        {
            if ((uint)index < (uint)_channels.Count) _channels[index].Name = name;
        }

        public float GetWeight(int index)
        {
            return (uint)index < (uint)_channels.Count ? _channels[index].Weight : 0f;
        }

        public void SetWeight(int index, float weight)
        {
            if (index <= 0 || index >= _channels.Count) return;
            weight = math.saturate(weight);
            var channel = _channels[index];
            if (channel.Weight == weight) return;
            channel.Weight = weight;
            _blendDirty = true;
        }

        public MorphInterpolation GetInterpolation(int index)
        {
            return (uint)index < (uint)_channels.Count ? _channels[index].Interpolation : MorphInterpolation.Linear;
        }

        public void SetInterpolation(int index, MorphInterpolation interpolation)
        {
            if ((uint)index >= (uint)_channels.Count || _channels[index].Interpolation == interpolation) return;
            _channels[index].Interpolation = interpolation;
            _packDirty = true;
            _blendDirty = true;
        }

        public AnimationCurve GetCurve(int index)
        {
            return (uint)index < (uint)_channels.Count ? _channels[index].Curve : null;
        }

        public void SetCurve(int index, AnimationCurve curve)
        {
            if ((uint)index >= (uint)_channels.Count) return;
            _channels[index].Curve = curve;
            _blendDirty = true;
        }

        public int GetPointCount(int index)
        {
            return (uint)index < (uint)_channels.Count ? _channels[index].Points.Length : 0;
        }

        public bool IsChannelValid(int index)
        {
            if ((uint)index >= (uint)_channels.Count) return false;
            var count = _channels[0].Points.Length;
            return count > 0 && _channels[index].Points.Length == count;
        }

        public void Apply()
        {
            if (!_packed.IsCreated) return;
            if (_packDirty) Pack();
            var spline = Spline;
            if (_pointCount == 0 || spline == null || !spline.isActiveAndEnabled) return;
            _blendDirty = false;
            var channelCount = _slots.Count;
            FillWeights();
            _output.ResizeUninitialized(_pointCount);
            MorphBlender.Blend(_packed.GetUnsafePtr(), _pointCount, channelCount, _weights.GetUnsafePtr(), _modes.GetUnsafePtr(), _output.GetUnsafePtr());
            spline.SetPoints(_output.AsArray(), spline.Space);
            _appliedWeights.CopyFrom(_weights);
            _appliedModes.CopyFrom(_modes);
#if UNITY_EDITOR
            ApplyCount++;
#endif
        }

        void FillWeights()
        {
            var channelCount = _slots.Count;
            _weights.ResizeUninitialized(channelCount);
            for (var k = 0; k < channelCount; k++) _weights[k] = _channels[_slots[k]].EffectiveWeight;
        }

        bool BlendChanged()
        {
            if (_packDirty) Pack();
            FillWeights();
            var count = _weights.Length;
            if (_appliedWeights.Length == 0)
            {
                for (var k = 0; k < count; k++)
                {
                    if (_weights[k] > 0f) return true;
                }
                return false;
            }
            if (_appliedWeights.Length != count || _appliedModes.Length != _modes.Length) return true;
            for (var k = 0; k < count; k++)
            {
                if (_weights[k] != _appliedWeights[k] || _modes[k] != _appliedModes[k]) return true;
            }
            return false;
        }

        void OnEnable()
        {
            _container = GetComponent<SplineContainer>();
            _packed = new NativeList<ControlPoint>(0, Allocator.Persistent);
            _weights = new NativeList<float>(0, Allocator.Persistent);
            _modes = new NativeList<int>(0, Allocator.Persistent);
            _output = new NativeList<ControlPoint>(0, Allocator.Persistent);
            _appliedWeights = new NativeList<float>(0, Allocator.Persistent);
            _appliedModes = new NativeList<int>(0, Allocator.Persistent);
            _packDirty = true;
            SplineSystem.AddMorph(this);
        }

        void OnDisable()
        {
            SplineSystem.RemoveMorph(this);
            if (_packed.IsCreated) _packed.Dispose();
            if (_weights.IsCreated) _weights.Dispose();
            if (_modes.IsCreated) _modes.Dispose();
            if (_output.IsCreated) _output.Dispose();
            if (_appliedWeights.IsCreated) _appliedWeights.Dispose();
            if (_appliedModes.IsCreated) _appliedModes.Dispose();
        }

        void OnValidate()
        {
            Revalidate();
        }

        internal void Revalidate()
        {
            _cycleDuration = math.max(_cycleDuration, MinCycleDuration);
            if (_channels == null) _channels = new List<MorphChannel>();
            _packDirty = true;
            _validated = true;
        }

        internal void Tick()
        {
            if (_validated && _packed.IsCreated)
            {
                _validated = false;
                if (BlendChanged()) _blendDirty = true;
            }
            if (_cycle && Application.isPlaying) Advance(Time.deltaTime);
            if (_blendDirty) Apply();
        }

        void Pack()
        {
            _packDirty = false;
            _slots.Clear();
            _packed.Clear();
            _modes.Clear();
            _pointCount = _channels.Count > 0 ? _channels[0].Points.Length : 0;
            if (_pointCount == 0) return;
            Append(_channels[0].Points);
            for (var i = 1; i < _channels.Count; i++)
            {
                if (!IsChannelValid(i)) continue;
                _slots.Add(i);
                _modes.Add((int)_channels[i].Interpolation);
                Append(_channels[i].Points);
            }
        }

        void Append(ControlPoint[] points)
        {
            fixed (ControlPoint* source = points)
            {
                _packed.AddRange(source, points.Length);
            }
        }

        ControlPoint[] Capture(ControlPoint[] reuse)
        {
            var spline = Spline;
            var count = spline != null ? spline.PointCount : 0;
            var points = reuse != null && reuse.Length == count ? reuse : count == 0 ? Array.Empty<ControlPoint>() : new ControlPoint[count];
            if (count > 0) spline.GetPoints(points, spline.Space);
            return points;
        }
    }
}
