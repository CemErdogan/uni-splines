using System.Collections.Generic;
using UnityEngine;

namespace UniSplines
{
    public sealed partial class SplineContainer
    {
        [SerializeField] List<SplineNode> _nodes = new List<SplineNode>();

        public void ConnectNode(SplineNode node, int pointIndex)
        {
            if (node != null) node.AddConnection(this, pointIndex);
        }

        public void DisconnectNode(int pointIndex)
        {
            var node = GetNode(pointIndex);
            if (!ReferenceEquals(node, null)) node.RemoveConnection(this, pointIndex);
        }

        public SplineNode GetNode(int pointIndex)
        {
            for (var i = 0; i < _nodes.Count; i++)
            {
                var node = _nodes[i];
                if (!ReferenceEquals(node, null) && node.HasConnection(this, pointIndex)) return node;
            }
            return null;
        }

        public void GetJunctions(int pointIndex, List<SplineNode.Connection> results)
        {
            results.Clear();
            var node = GetNode(pointIndex);
            if (ReferenceEquals(node, null)) return;
            for (var k = 0; k < node.ConnectionCount; k++)
            {
                var connection = node.GetConnection(k);
                if (ReferenceEquals(connection.Spline, this) && connection.PointIndex == pointIndex) continue;
                results.Add(connection);
            }
        }

        public void GetJunctions(double from, double to, List<SplineJunction> results)
        {
            results.Clear();
            var low = from < to ? from : to;
            var high = from < to ? to : from;
            for (var i = 0; i < _nodes.Count; i++)
            {
                var node = _nodes[i];
                if (ReferenceEquals(node, null)) continue;
                for (var k = 0; k < node.ConnectionCount; k++)
                {
                    var own = node.GetConnection(k);
                    if (!ReferenceEquals(own.Spline, this)) continue;
                    var percent = GetPointPercent(own.PointIndex);
                    if (percent < low || percent > high) continue;
                    for (var j = 0; j < node.ConnectionCount; j++)
                    {
                        if (j != k) results.Add(new SplineJunction { PointIndex = own.PointIndex, Percent = percent, Node = node, Connection = node.GetConnection(j) });
                    }
                }
            }
            for (var i = 1; i < results.Count; i++)
            {
                var current = results[i];
                var j = i - 1;
                while (j >= 0 && results[j].Percent > current.Percent)
                {
                    results[j + 1] = results[j];
                    j--;
                }
                results[j + 1] = current;
            }
        }

        internal void AttachNode(SplineNode node)
        {
            if (!_nodes.Contains(node)) _nodes.Add(node);
        }

        internal void DetachNode(SplineNode node)
        {
            _nodes.Remove(node);
        }

        void SyncNode(int pointIndex)
        {
            var node = GetNode(pointIndex);
            if (!ReferenceEquals(node, null)) node.PointChanged(this, pointIndex);
        }

        void SyncNodes()
        {
            for (var i = _nodes.Count - 1; i >= 0; i--)
            {
                if (i >= _nodes.Count) continue;
                var node = _nodes[i];
                if (ReferenceEquals(node, null)) continue;
                for (var k = 0; k < node.ConnectionCount; k++)
                {
                    var connection = node.GetConnection(k);
                    if (ReferenceEquals(connection.Spline, this)) node.PointChanged(this, connection.PointIndex);
                }
            }
        }

        void NodesInserted(int index)
        {
            for (var i = _nodes.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(_nodes[i], null)) _nodes[i].ShiftConnections(this, index, 1);
            }
        }

        void NodesRemoved(int index)
        {
            for (var i = _nodes.Count - 1; i >= 0; i--)
            {
                if (i >= _nodes.Count) continue;
                var node = _nodes[i];
                if (ReferenceEquals(node, null)) continue;
                node.RemoveConnection(this, index);
                node.ShiftConnections(this, index + 1, -1);
            }
        }

        void NodesMoved(int after, SplineContainer destination)
        {
            for (var i = _nodes.Count - 1; i >= 0; i--)
            {
                if (i >= _nodes.Count) continue;
                var node = _nodes[i];
                if (!ReferenceEquals(node, null)) node.MoveConnections(this, after, destination);
            }
        }

        void NodesShifted(int delta)
        {
            for (var i = _nodes.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(_nodes[i], null)) _nodes[i].ShiftConnections(this, 0, delta);
            }
        }

        void NodesRemapped(int count, int offset, bool reversed)
        {
            for (var i = _nodes.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(_nodes[i], null)) _nodes[i].RemapConnections(this, count, offset, reversed);
            }
        }

        void TrimNodes(int count)
        {
            for (var i = _nodes.Count - 1; i >= 0; i--)
            {
                if (i >= _nodes.Count) continue;
                if (!ReferenceEquals(_nodes[i], null)) _nodes[i].TrimConnections(this, count);
            }
        }

        void OnDestroy()
        {
            for (var i = _nodes.Count - 1; i >= 0; i--)
            {
                var node = _nodes[i];
                if (node != null) node.ForgetSpline(this);
            }
            _nodes.Clear();
        }
    }
}
