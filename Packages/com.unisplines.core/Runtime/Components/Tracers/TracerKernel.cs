using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class TracerKernel
    {
        const double MinLength = 1e-9;
        const double MinDuration = 1e-6;
        const int MaxLegs = 4;

        [BurstCompile]
        public static void Step(SplineData* spline, [NoAlias] TracerState* state, [NoAlias] TracerEvents* events, [NoAlias] TracerMove* move)
        {
            Move(spline, ref *state, events, *move);
        }

        [BurstCompile]
        public static void Place([NoAlias] TracerState* state, [NoAlias] CurveSample* modified, [NoAlias] TracerPose* pose)
        {
            *modified = Modified(*state);
            Solve(ref *state, *modified, ref *pose);
        }

        [BurstCompile]
        public static void StepAndPlace(SplineData* spline, [NoAlias] TracerState* state, [NoAlias] TracerEvents* events, [NoAlias] TracerMove* move, [NoAlias] CurveSample* modified, [NoAlias] TracerPose* pose)
        {
            Move(spline, ref *state, events, *move);
            *modified = Modified(*state);
            Solve(ref *state, *modified, ref *pose);
        }

        public static CurveSample Modified(in TracerState s)
        {
            var sample = s.Sample;
            if (s.Modifiers != null && !s.Modifiers->IsEmpty) UserSampleBuilder.Apply(ref sample, sample.Percent, *s.Modifiers);
            return sample;
        }

        public static void Move(SplineData* spline, ref TracerState s, TracerEvents* events, in TracerMove move)
        {
            Refresh(spline, ref s);
            var length = s.Clip.Length;
            var wrap = FollowWrap.Default;
            var teleport = -1.0;
            double delta;
            switch (move.Kind)
            {
                case TracerMoveKind.Auto:
                    if (s.Kind == TracerKind.Follower)
                    {
                        delta = FollowerDelta(ref s, move.DeltaTime);
                        wrap = s.Wrap;
                    }
                    else if (s.Kind == TracerKind.Positioner)
                    {
                        teleport = s.TargetIsPercent ? DistanceAtClipPercent(spline, s.Clip, s.Target) : math.clamp(s.Target, 0.0, length);
                        delta = teleport - s.Distance;
                    }
                    else
                    {
                        delta = 0.0;
                    }
                    break;
                case TracerMoveKind.Relative:
                    delta = move.Value * s.Direction;
                    wrap = s.Wrap;
                    break;
                case TracerMoveKind.Distance:
                    teleport = math.clamp(move.Value, 0.0, length);
                    delta = teleport - s.Distance;
                    break;
                case TracerMoveKind.Percent:
                    teleport = DistanceAtClipPercent(spline, s.Clip, move.Value);
                    delta = teleport - s.Distance;
                    break;
                case TracerMoveKind.Global:
                    teleport = DistanceAtGlobal(spline, s.Clip, move.Value);
                    delta = teleport - s.Distance;
                    break;
                default:
                    delta = NearestDelta(spline, ref s, move.Value, out wrap);
                    break;
            }
            Advance(spline, s.Clip, ref s.Distance, ref s.Direction, delta, wrap, events);
            if (teleport >= 0.0) s.Distance = teleport;
            Evaluate(spline, ref s);
        }

        public static void Refresh(SplineData* spline, ref TracerState s)
        {
            if (!s.Stale && s.Version == spline->Version) return;
            var previous = s.Clip;
            Clip(spline, s.ClipFrom, s.ClipTo, out s.Clip);
            if (!s.Rebound && previous.Length > MinLength && previous.From == s.Clip.From && previous.To == s.Clip.To) s.Distance *= s.Clip.Length / previous.Length;
            s.Distance = math.clamp(s.Distance, 0.0, s.Clip.Length);
            s.Rebound = false;
            s.Version = spline->Version;
            s.Stale = false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Clip(SplineData* spline, double clipFrom, double clipTo, out TracerClip clip)
        {
            var segmentCount = spline->Segments.Length;
            var total = segmentCount == 0 ? 0.0 : SplineLocator.TotalLength(spline);
            var from = math.clamp(clipFrom, 0.0, 1.0);
            var to = math.clamp(clipTo, 0.0, 1.0);
            var wraps = from > to;
            if (wraps && !spline->Closed)
            {
                to = from;
                wraps = false;
            }
            if (wraps && from >= 1.0)
            {
                from = 0.0;
                wraps = false;
            }
            if (wraps && to <= 0.0)
            {
                to = 1.0;
                wraps = false;
            }
            var origin = 0.0;
            var end = 0.0;
            if (total > 0.0)
            {
                origin = from <= 0.0 ? 0.0 : SplineLocator.DistanceAtPercent(spline, from, segmentCount);
                end = to >= 1.0 ? total : SplineLocator.DistanceAtPercent(spline, to, segmentCount);
            }
            clip.From = from;
            clip.To = to;
            clip.Wraps = wraps;
            clip.Total = total;
            clip.Origin = origin;
            clip.Length = math.max(wraps ? total - origin + end : end - origin, 0.0);
        }

        static double FollowerDelta(ref TracerState s, float deltaTime)
        {
            if (!s.Follow || deltaTime <= 0f) return 0.0;
            double speed = s.FollowMode == FollowMode.Time ? (s.Duration > MinDuration ? s.Clip.Length / s.Duration : 0.0) : s.Speed;
            if (s.SpeedKeyCount > 0) speed = ModifiedSpeed(ref s, speed);
            return math.max(speed, 0.0) * deltaTime * s.Direction;
        }

        static double ModifiedSpeed(ref TracerState s, double speed)
        {
            var percent = s.Sample.Percent;
            for (var i = 0; i < s.SpeedKeyCount; i++)
            {
                ref var key = ref s.SpeedKeys[i];
                var weight = key.Region.Weight(percent) * s.SpeedBlend;
                if (weight <= 0f) continue;
                if (key.Mode == SpeedModifierMode.Multiply) speed *= math.lerp(1f, key.Value, weight);
                else speed += key.Value * weight;
            }
            return speed;
        }

        public static double DistanceAtClipPercent(SplineData* spline, in TracerClip clip, double percent)
        {
            if (percent <= 0.0 || clip.Total <= 0.0) return 0.0;
            if (percent >= 1.0) return clip.Length;
            var global = new ClipRange(clip.From, clip.To).Unclip(percent);
            return Relative(clip, SplineLocator.DistanceAtPercent(spline, global, spline->Segments.Length));
        }

        static double DistanceAtGlobal(SplineData* spline, in TracerClip clip, double global)
        {
            if (clip.Total <= 0.0) return 0.0;
            return Relative(clip, SplineLocator.WrapDistance(spline, global, clip.Total));
        }

        static double Relative(in TracerClip clip, double distance)
        {
            return math.clamp(new ClipRange(clip.From, clip.To).Window.Distance(distance, clip.Origin, clip.Total), 0.0, clip.Length);
        }

        static double NearestDelta(SplineData* spline, ref TracerState s, double target, out FollowWrap wrap)
        {
            var length = s.Clip.Length;
            if (spline->Closed && s.Clip.From <= 0.0 && s.Clip.To >= 1.0 && length > MinLength)
            {
                target -= math.floor(target / length) * length;
                var delta = target - s.Distance;
                if (delta > 0.5 * length) delta -= length;
                else if (delta < -0.5 * length) delta += length;
                wrap = FollowWrap.Loop;
                return delta;
            }
            wrap = FollowWrap.Default;
            return math.clamp(target, 0.0, length) - s.Distance;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void Advance(SplineData* spline, in TracerClip clip, ref double distance, ref int direction, double delta, FollowWrap wrap, TracerEvents* events)
        {
            var length = clip.Length;
            if (delta == 0.0 || length <= MinLength) return;
            var sign = delta > 0.0 ? 1 : -1;
            var remaining = math.abs(delta);
            if (wrap == FollowWrap.Loop && remaining > length) remaining -= math.floor(remaining / length) * length;
            else if (wrap == FollowWrap.PingPong && remaining > 2.0 * length) remaining -= math.floor(remaining / (2.0 * length)) * 2.0 * length;
            var d = distance;
            var inclusive = false;
            for (var leg = 0; leg < MaxLegs; leg++)
            {
                var forward = sign > 0;
                var boundary = forward ? length : 0.0;
                var available = forward ? length - d : d;
                if (remaining < available)
                {
                    var next = d + sign * remaining;
                    if (events != null) AddCrossing(spline, clip, d, next, inclusive, forward, events);
                    d = next;
                    break;
                }
                if (events != null) AddCrossing(spline, clip, d, boundary, inclusive, forward, events);
                remaining -= available;
                d = boundary;
                if (wrap == FollowWrap.Default)
                {
                    if (events != null && available > 0.0) events->AddBoundary(forward);
                    break;
                }
                if (events != null) events->AddBoundary(forward);
                if (wrap == FollowWrap.Loop)
                {
                    d = forward ? 0.0 : length;
                    inclusive = true;
                }
                else
                {
                    sign = -sign;
                    direction = -direction;
                    inclusive = false;
                }
            }
            distance = d;
        }

        static void AddCrossing(SplineData* spline, in TracerClip clip, double a, double b, bool inclusive, bool forward, TracerEvents* e)
        {
            if (e->SkipsCrossings != 0 || (a == b && !inclusive)) return;
            var total = clip.Total;
            var ga = clip.Origin + a;
            var gb = clip.Origin + b;
            if (clip.Wraps)
            {
                if (forward)
                {
                    if (ga >= total)
                    {
                        ga -= total;
                        gb -= total;
                    }
                    else if (gb > total)
                    {
                        e->AddCrossing(EndpointPercent(spline, clip, a, ga), 1.0, inclusive, true);
                        e->AddCrossing(0.0, EndpointPercent(spline, clip, b, gb - total), true, true);
                        return;
                    }
                }
                else
                {
                    if (gb >= total)
                    {
                        ga -= total;
                        gb -= total;
                    }
                    else if (ga > total)
                    {
                        e->AddCrossing(EndpointPercent(spline, clip, a, ga - total), 0.0, inclusive, false);
                        e->AddCrossing(1.0, EndpointPercent(spline, clip, b, gb), true, false);
                        return;
                    }
                }
            }
            e->AddCrossing(EndpointPercent(spline, clip, a, ga), EndpointPercent(spline, clip, b, gb), inclusive, forward);
        }

        static double EndpointPercent(SplineData* spline, in TracerClip clip, double distance, double global)
        {
            if (distance <= 0.0) return clip.From;
            if (distance >= clip.Length) return clip.To;
            return SplineLocator.PercentAtDistance(spline, global, spline->Segments.Length);
        }

        public static void Evaluate(SplineData* spline, ref TracerState s)
        {
            ref var clip = ref s.Clip;
            var segmentCount = spline->Segments.Length;
            if (segmentCount == 0 || clip.Total <= 0.0)
            {
                s.Sample = SplineEvaluator.Sample(spline, clip.From);
                s.Sample.Percent = 0.0;
                return;
            }
            var global = clip.Origin + s.Distance;
            if (global > clip.Total) global -= clip.Total;
            SplineLocator.LocateDistance(spline, global, segmentCount, out var segment, out var u);
            var sample = SplineEvaluator.SegmentSample(spline, spline->WorldSpace, segment, u, 0.0);
            if (s.Distance <= 0.0) sample.Percent = 0.0;
            else if (s.Distance >= clip.Length) sample.Percent = 1.0;
            else sample.Percent = new ClipRange(clip.From, clip.To).Clip(SplineLocator.PercentOf(spline, global, segmentCount, segment, u));
            s.Sample = sample;
        }

        public static void Solve(ref TracerState s, in CurveSample sample, ref TracerPose pose)
        {
            ref var m = ref s.Motion;
            var forward = sample.Forward;
            var up = sample.Up;
            var basePosition = sample.Position + math.cross(up, forward) * m.Offset.x + up * m.Offset.y;
            var facing = s.FaceDirection && s.Direction < 0 ? -forward : forward;
            var frame = m.Is2D ? quaternion.RotateZ(math.atan2(facing.y, facing.x)) : quaternion.LookRotationSafe(facing, up);
            var baseRotation = math.mul(frame, m.RotationOffset);
            var position = basePosition;
            var rotation = baseRotation;
            if (m.RetainPosition) position = s.HasBase ? basePosition + math.mul(baseRotation, math.mul(math.inverse(s.BaseRotation), pose.Position - s.BasePosition)) : pose.Position;
            if (m.RetainRotation) rotation = s.HasBase ? math.mul(baseRotation, math.mul(math.inverse(s.BaseRotation), pose.Rotation)) : pose.Rotation;
            s.BasePosition = basePosition;
            s.BaseRotation = baseRotation;
            s.HasBase = true;
            pose.Position = math.select(pose.Position, position, m.ApplyPosition);
            if (math.all(m.ApplyRotation))
            {
                pose.Rotation = math.normalize(rotation);
            }
            else if (math.any(m.ApplyRotation))
            {
                var target = math.EulerZXY(rotation);
                var current = math.EulerZXY(pose.Rotation);
                pose.Rotation = quaternion.EulerZXY(math.select(current, target, m.ApplyRotation));
            }
            pose.Scale = math.select(pose.Scale, m.BaseScale * sample.Size, m.ApplyScale);
        }
    }
}
