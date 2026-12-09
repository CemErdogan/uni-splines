using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    static unsafe class FrameTransport
    {
        const float StepAngleDegrees = 15f;
        const int MaxSteps = 16;

        public static void Update(SplineData* data, bool all, bool rigidChanged, int first, int last, int segmentCount)
        {
            if (data->FrameMode != FrameMode.MinimalTwist)
            {
                data->Frames.Clear();
                data->RigidFrames.Clear();
                return;
            }
            if (data->Is2D)
            {
                Reserve(data, segmentCount);
                return;
            }
            if (all || data->Frames.Length != segmentCount)
            {
                data->Frames.Resize(segmentCount, NativeArrayOptions.UninitializedMemory);
                first = 0;
                last = segmentCount - 1;
                all = true;
            }
            var space = data->ShapeSpace;
            var frames = data->Frames.Ptr;
            for (var k = first; k <= last; k++)
            {
                var segment = SplineMath.Wrap(k, segmentCount);
                frames[segment] = Build(data, space, segment);
            }
            UpdateRigid(data, all || rigidChanged, first, last, segmentCount);
        }

        public static void Reserve(SplineData* data, int segmentCount)
        {
            data->Frames.Resize(segmentCount, NativeArrayOptions.ClearMemory);
            data->RigidFrames.Resize(data->Transform.RigidIsIdentity ? 0 : segmentCount, NativeArrayOptions.ClearMemory);
        }

        static void UpdateRigid(SplineData* data, bool all, int first, int last, int segmentCount)
        {
            if (data->Transform.RigidIsIdentity)
            {
                data->RigidFrames.Clear();
                return;
            }
            if (all || data->RigidFrames.Length != segmentCount)
            {
                data->RigidFrames.Resize(segmentCount, NativeArrayOptions.UninitializedMemory);
                first = 0;
                last = segmentCount - 1;
            }
            var frames = data->Frames.Ptr;
            var rigidFrames = data->RigidFrames.Ptr;
            for (var k = first; k <= last; k++)
            {
                var segment = SplineMath.Wrap(k, segmentCount);
                var frame = frames[segment];
                frame.StartUp = data->RigidVector(frame.StartUp);
                frame.StartForward = data->RigidVector(frame.StartForward);
                rigidFrames[segment] = frame;
            }
        }

        static SegmentFrame Build(SplineData* data, in EvaluationSpace space, int segment)
        {
            ref var attributes = ref space.Attributes[segment];
            var startForward = SplineEvaluator.Forward(data, space, segment, 0f);
            var endForward = SplineEvaluator.Forward(data, space, segment, 1f);
            var frame = new SegmentFrame
            {
                StartUp = SplineMath.OrthonormalUp(startForward, attributes.StartNormal),
                StartForward = startForward,
                Steps = StepCount(space.Segments[segment], startForward, endForward)
            };
            var transported = Transport(space.Segments[segment], data, space, segment, frame, 1f, endForward);
            var target = SplineMath.OrthonormalUp(endForward, attributes.EndNormal);
            frame.Twist = math.atan2(math.dot(target, math.cross(endForward, transported)), math.dot(target, transported));
            return frame;
        }

        static int StepCount(in CubicSegment segment, float3 startForward, float3 endForward)
        {
            var polygonSteps = SampleBaker.AdaptiveCount(segment, StepAngleDegrees, MaxSteps);
            var endAngle = math.atan2(math.length(math.cross(startForward, endForward)), math.dot(startForward, endForward));
            var endSteps = math.clamp((int)math.ceil(endAngle / math.radians(StepAngleDegrees)), 1, MaxSteps);
            return math.max(polygonSteps, endSteps);
        }

        public static float3 Up(SplineData* data, in EvaluationSpace space, int segment, float u, float3 forward)
        {
            ref var frame = ref space.Frames[segment];
            var transported = Transport(space.Segments[segment], data, space, segment, frame, u, forward);
            math.sincos(frame.Twist * SplineMath.Ease(data->NormalEase, u), out var sin, out var cos);
            return SplineMath.OrthonormalUp(forward, transported * cos + math.cross(forward, transported) * sin);
        }

        static float3 Transport(in CubicSegment c, SplineData* data, in EvaluationSpace space, int segment, in SegmentFrame frame, float u, float3 forward)
        {
            var scaleSq = math.max(math.lengthsq(c.C1.xyz), math.max(math.lengthsq(c.C2.xyz), math.lengthsq(c.C3.xyz)));
            var chordThresholdSq = math.max(scaleSq * SplineMath.RelativeDegenerateSq, SplineMath.DirectionEpsilonSq);
            var steps = frame.Steps;
            var up = frame.StartUp;
            var from = 0f;
            var fromForward = frame.StartForward;
            var whole = math.min((int)(u * steps), steps);
            var averaged = data->Type == SplineType.Linear && data->LinearAverageDirection;
            for (var j = 1; j <= whole; j++)
            {
                var to = j / (float)steps;
                var derivative = (math.mad(c.C2, 2f * to, c.C1) + c.C3 * (3f * to * to)).xyz;
                if (averaged || !SplineMath.TryNormalize(derivative, chordThresholdSq, out var toForward)) toForward = SplineEvaluator.Forward(data, space, segment, to);
                up = DoubleReflect(c, from, to, fromForward, toForward, up, chordThresholdSq);
                from = to;
                fromForward = toForward;
            }
            return u > from ? DoubleReflect(c, from, u, fromForward, forward, up, chordThresholdSq) : up;
        }

        static float3 DoubleReflect(in CubicSegment c, float from, float to, float3 fromForward, float3 toForward, float3 up, float chordThresholdSq)
        {
            var chord = (c.C1 + c.C2 * (from + to) + c.C3 * (from * from + from * to + to * to)).xyz;
            var chordSq = math.dot(chord, chord);
            if (chordSq < chordThresholdSq)
            {
                chord = fromForward;
                chordSq = 1f;
            }
            var scale = 2f / chordSq;
            var reflectedUp = up - chord * (scale * math.dot(chord, up));
            var reflectedForward = fromForward - chord * (scale * math.dot(chord, fromForward));
            var second = toForward - reflectedForward;
            var secondSq = math.dot(second, second);
            if (secondSq < SplineMath.DirectionEpsilonSq) return reflectedUp;
            return reflectedUp - second * (2f / secondSq * math.dot(second, reflectedUp));
        }
    }
}
