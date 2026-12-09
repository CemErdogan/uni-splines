using Unity.Mathematics;

namespace UniSplines
{
    unsafe struct ProjectionSearch
    {
        const float LeafWidth = 1f / 8f;
        const int MaxNewtonSteps = 8;
        const int MaxHalvings = 4;
        const float MinHessianRatio = 1e-3f;
        const float ConvergedStep = 1e-7f;
        const int StackCapacity = 8;
        const float TieRelative = 1e-5f;
        const float TieAbsolute = 1e-6f;
        const float StraightRelativeSq = 1e-14f;
        const float MinStepDenominator = 1e-30f;
        const float Third = 1f / 3f;

        struct Node
        {
            public float4 P0;
            public float4 P1;
            public float4 P2;
            public float4 P3;
            public float U0;
            public float U1;
            public float LowerSq;
        }

        readonly CubicSegment* _segments;
        readonly SegmentBox* _boxes;
        readonly SegmentBox* _blocks;
        readonly float4 _query;
        readonly int _segmentCount;
        readonly bool _closed;
        float _hintSq;
        int _hintSegment;
        float _hintU;

        public float BestSq;
        public int BestSegment;
        public float BestU;

        public ProjectionSearch(CubicSegment* segments, SegmentBox* boxes, SegmentBox* blocks, int segmentCount, bool closed, float3 query)
        {
            _segments = segments;
            _boxes = boxes;
            _blocks = blocks;
            _segmentCount = segmentCount;
            _closed = closed;
            _query = new float4(query, 0f);
            _hintSq = float.MaxValue;
            _hintSegment = 0;
            _hintU = 0f;
            BestSq = float.MaxValue;
            BestSegment = 0;
            BestU = 0f;
        }

        public void SeedHint(int segment, float u, in ProjectionRange range)
        {
            Refine(segment, u, range, out _hintU, out _hintSq);
            _hintSegment = segment;
            var start = range.Start(segment);
            var end = range.End(segment);
            var neighbor = _hintU >= end ? Neighbor(segment, 1, range) : _hintU <= start ? Neighbor(segment, -1, range) : -1;
            if (neighbor >= 0)
            {
                Refine(neighbor, _hintU >= end ? range.Start(neighbor) : range.End(neighbor), range, out var neighborU, out var neighborSq);
                if (neighborSq < _hintSq)
                {
                    _hintSegment = neighbor;
                    _hintU = neighborU;
                    _hintSq = neighborSq;
                }
            }
            Offer(_hintSegment, _hintU, _hintSq);
        }

        public void PreferHint()
        {
            if (_hintSq == float.MaxValue) return;
            var scale = math.cmax(math.abs(_query.xyz));
            var band = math.sqrt(BestSq) * (1f + TieRelative) + TieAbsolute * scale;
            if (_hintSq > band * band) return;
            BestSq = _hintSq;
            BestSegment = _hintSegment;
            BestU = _hintU;
        }

        void Refine(int segment, float u, in ProjectionRange range, out float bestU, out float bestSq)
        {
            var c = Relative(segment);
            var start = range.Start(segment);
            var end = range.End(segment);
            if (IsStraight(c)) Straight(c, start, end, out bestU, out bestSq);
            else Newton(c, math.clamp(u, start, end), start, end, out bestU, out bestSq);
        }

        int Neighbor(int segment, int step, in ProjectionRange range)
        {
            var next = segment + step;
            if (next >= range.First && next <= range.Last) return next;
            var full = range.First == 0 && range.FirstU <= 0f && range.Last == _segmentCount - 1 && range.LastU >= 1f;
            return _closed && full ? SplineMath.Wrap(next, _segmentCount) : -1;
        }

        public void Run(in ProjectionRange range)
        {
            SeedEndpoints(range);
            var bounds = stackalloc float[SegmentBounds.BlockSize];
            var order = stackalloc int[SegmentBounds.BlockSize];
            var stack = stackalloc Node[StackCapacity];
            var firstBlock = range.First >> SegmentBounds.BlockShift;
            var lastBlock = range.Last >> SegmentBounds.BlockShift;
            var nearestBlock = firstBlock;
            var nearestSq = float.MaxValue;
            for (var block = firstBlock; block <= lastBlock; block++)
            {
                var distanceSq = _blocks[block].DistanceSq(_query);
                if (distanceSq >= nearestSq) continue;
                nearestSq = distanceSq;
                nearestBlock = block;
            }
            ExploreBlock(nearestBlock, range, bounds, order, stack);
            for (var block = firstBlock; block <= lastBlock; block++)
            {
                if (block == nearestBlock || _blocks[block].DistanceSq(_query) >= BestSq) continue;
                ExploreBlock(block, range, bounds, order, stack);
            }
        }

        void ExploreBlock(int block, in ProjectionRange range, float* bounds, int* order, Node* stack)
        {
            var chunk = math.max(block << SegmentBounds.BlockShift, range.First);
            var end = math.min((block + 1) << SegmentBounds.BlockShift, range.Last + 1);
            var query = _query;
            for (var segment = chunk; segment < end; segment++) bounds[segment - chunk] = _boxes[segment].DistanceSq(query);
            var candidates = 0;
            var limit = BestSq;
            for (var segment = chunk; segment < end; segment++)
            {
                var bound = bounds[segment - chunk];
                if (bound >= limit) continue;
                var k = candidates++;
                while (k > 0 && bounds[order[k - 1] - chunk] > bound)
                {
                    order[k] = order[k - 1];
                    k--;
                }
                order[k] = segment;
            }
            for (var k = 0; k < candidates; k++)
            {
                var segment = order[k];
                if (bounds[segment - chunk] >= BestSq) break;
                Explore(segment, range.Start(segment), range.End(segment), stack);
            }
        }

        void SeedEndpoints(in ProjectionRange range)
        {
            var first = Relative(range.First);
            var last = Relative(range.Last);
            Offer(range.First, range.FirstU, LengthSq(Position(first, range.FirstU)));
            Offer(range.Last, range.LastU, LengthSq(Position(last, range.LastU)));
        }

        void Explore(int segment, float start, float end, Node* stack)
        {
            var c = Relative(segment);
            if (IsStraight(c))
            {
                Straight(c, start, end, out var straightU, out var straightSq);
                Offer(segment, straightU, straightSq);
                return;
            }
            var root = SubCurve(c, start, end);
            Offer(segment, start, LengthSq(root.P0));
            Offer(segment, end, LengthSq(root.P3));
            if (root.LowerSq >= BestSq) return;
            var top = 0;
            stack[top++] = root;
            while (top > 0)
            {
                var node = stack[--top];
                if (node.LowerSq >= BestSq) continue;
                var width = node.U1 - node.U0;
                if (width <= LeafWidth)
                {
                    var guess = node.U0 + width * ChordFraction(node.P0, node.P3);
                    Newton(c, guess, math.max(start, node.U0 - width), math.min(end, node.U1 + width), out var leafU, out var leafSq);
                    Offer(segment, leafU, leafSq);
                    continue;
                }
                Split(node, out var left, out var right);
                Offer(segment, left.U1, LengthSq(left.P3));
                var limit = BestSq;
                if (left.LowerSq <= right.LowerSq)
                {
                    if (right.LowerSq < limit) stack[top++] = right;
                    if (left.LowerSq < limit) stack[top++] = left;
                }
                else
                {
                    if (left.LowerSq < limit) stack[top++] = left;
                    if (right.LowerSq < limit) stack[top++] = right;
                }
            }
        }

        static float ChordFraction(float4 start, float4 end)
        {
            var chord = end - start;
            return math.saturate(-math.dot(start, chord) / math.max(math.dot(chord, chord), MinStepDenominator));
        }

        CubicSegment Relative(int segment)
        {
            var c = _segments[segment];
            c.C0 -= _query;
            return c;
        }

        static bool IsStraight(in CubicSegment c)
        {
            return math.dot(c.C2, c.C2) + math.dot(c.C3, c.C3) <= StraightRelativeSq * math.dot(c.C1, c.C1);
        }

        static void Straight(in CubicSegment c, float start, float end, out float u, out float distanceSq)
        {
            var lengthSq = math.dot(c.C1, c.C1);
            u = lengthSq > MinStepDenominator ? math.clamp(-math.dot(c.C0, c.C1) / lengthSq, start, end) : start;
            distanceSq = LengthSq(Position(c, u));
        }

        static Node SubCurve(in CubicSegment c, float start, float end)
        {
            var width = end - start;
            var d0 = Position(c, start);
            var d1 = width * Derivative(c, start);
            var d2 = width * width * math.mad(c.C3, 3f * start, c.C2);
            var d3 = width * width * width * c.C3;
            var node = new Node
            {
                P0 = d0,
                P1 = math.mad(d1, Third, d0),
                P2 = d0 + (2f * d1 + d2) * Third,
                P3 = d0 + d1 + d2 + d3,
                U0 = start,
                U1 = end
            };
            node.LowerSq = LowerBoundSq(node);
            return node;
        }

        static void Split(in Node node, out Node left, out Node right)
        {
            var p01 = 0.5f * (node.P0 + node.P1);
            var p12 = 0.5f * (node.P1 + node.P2);
            var p23 = 0.5f * (node.P2 + node.P3);
            var p012 = 0.5f * (p01 + p12);
            var p123 = 0.5f * (p12 + p23);
            var middle = 0.5f * (p012 + p123);
            var u = 0.5f * (node.U0 + node.U1);
            left = new Node { P0 = node.P0, P1 = p01, P2 = p012, P3 = middle, U0 = node.U0, U1 = u };
            right = new Node { P0 = middle, P1 = p123, P2 = p23, P3 = node.P3, U0 = u, U1 = node.U1 };
            left.LowerSq = LowerBoundSq(left);
            right.LowerSq = LowerBoundSq(right);
        }

        static float LowerBoundSq(in Node node)
        {
            var low = math.min(math.min(node.P0, node.P1), math.min(node.P2, node.P3));
            var high = math.max(math.max(node.P0, node.P1), math.max(node.P2, node.P3));
            var gap = math.max(math.max(low, -high), 0f);
            return math.dot(gap, gap);
        }

        static void Newton(in CubicSegment c, float u, float low, float high, out float bestU, out float bestSq)
        {
            var offset = Position(c, u);
            var distanceSq = LengthSq(offset);
            for (var step = 0; step < MaxNewtonSteps; step++)
            {
                var tangent = Derivative(c, u);
                var curvature = math.mad(c.C3, 6f * u, 2f * c.C2);
                var speedSq = math.dot(tangent, tangent);
                if (speedSq <= MinStepDenominator) break;
                var hessian = speedSq + math.dot(offset, curvature);
                var denominator = hessian > MinHessianRatio * speedSq ? hessian : speedSq;
                var target = math.clamp(u - math.dot(offset, tangent) / denominator, low, high);
                var next = target;
                var nextOffset = Position(c, next);
                var nextSq = LengthSq(nextOffset);
                for (var halving = 0; halving < MaxHalvings && nextSq > distanceSq; halving++)
                {
                    next = 0.5f * (u + next);
                    nextOffset = Position(c, next);
                    nextSq = LengthSq(nextOffset);
                }
                if (nextSq > distanceSq) break;
                var moved = math.abs(next - u);
                u = next;
                offset = nextOffset;
                distanceSq = nextSq;
                if (moved <= ConvergedStep) break;
            }
            bestU = u;
            bestSq = distanceSq;
        }

        void Offer(int segment, float u, float distanceSq)
        {
            if (distanceSq >= BestSq) return;
            BestSq = distanceSq;
            BestSegment = segment;
            BestU = u;
        }

        static float4 Position(in CubicSegment c, float u)
        {
            return math.mad(c.C1, u, c.C0) + math.mad(c.C3, u, c.C2) * (u * u);
        }

        static float4 Derivative(in CubicSegment c, float u)
        {
            return math.mad(math.mad(c.C3, 3f * u, 2f * c.C2), u, c.C1);
        }

        static float LengthSq(float4 value)
        {
            return math.dot(value, value);
        }
    }
}
