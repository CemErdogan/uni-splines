using Unity.Mathematics;

namespace UniSplines
{
    struct TransformParts
    {
        const float OrthogonalTolerance = 1e-5f;
        const float ShapeTolerance = 1e-5f;
        const float MinAxisLength = 1e-12f;
        const float MinNormalScale = 1e-30f;

        public float3x3 Shape;
        public float3x3 ShapeNormal;
        public float3x3 Rotation;
        public float3 Translation;
        public float SizeScale;
        public bool RigidIsIdentity;

        public static TransformParts Identity => new TransformParts
        {
            Shape = float3x3.identity,
            ShapeNormal = float3x3.identity,
            Rotation = float3x3.identity,
            Translation = float3.zero,
            SizeScale = 1f,
            RigidIsIdentity = true
        };

        public static TransformParts Decompose(in float4x4 localToWorld, in TransformParts previous, out bool shapeChanged)
        {
            var linear = Linear(localToWorld);
            var lengths = new float3(math.length(linear.c0), math.length(linear.c1), math.length(linear.c2));
            var parts = new TransformParts { Translation = localToWorld.c3.xyz, SizeScale = math.csum(lengths) / 3f };
            if (IsOrthogonal(linear, lengths))
            {
                var scale = math.determinant(linear) < 0f ? new float3(-lengths.x, lengths.yz) : lengths;
                parts.Shape = float3x3.Scale(scale);
                parts.Rotation = new float3x3(linear.c0 / scale.x, linear.c1 / scale.y, linear.c2 / scale.z);
            }
            else
            {
                parts.Shape = linear;
                parts.Rotation = float3x3.identity;
            }
            shapeChanged = !SameShape(parts.Shape, previous.Shape) || math.abs(parts.SizeScale - previous.SizeScale) > ShapeTolerance * math.max(parts.SizeScale, previous.SizeScale);
            if (shapeChanged)
            {
                parts.ShapeNormal = NormalMatrix(parts.Shape);
            }
            else
            {
                parts.Shape = previous.Shape;
                parts.ShapeNormal = previous.ShapeNormal;
                parts.SizeScale = previous.SizeScale;
            }
            parts.RigidIsIdentity = IsIdentity(parts.Rotation) && math.all(parts.Translation == float3.zero);
            return parts;
        }

        public bool SameRigid(in TransformParts other)
        {
            return math.all(Rotation.c0 == other.Rotation.c0) && math.all(Rotation.c1 == other.Rotation.c1) && math.all(Rotation.c2 == other.Rotation.c2)
                && math.all(Translation == other.Translation);
        }

        public static float3x3 Linear(in float4x4 matrix)
        {
            return new float3x3(matrix.c0.xyz, matrix.c1.xyz, matrix.c2.xyz);
        }

        public static float MeanScale(in float3x3 linear)
        {
            return (math.length(linear.c0) + math.length(linear.c1) + math.length(linear.c2)) / 3f;
        }

        public static float3x3 NormalMatrix(in float3x3 linear)
        {
            var cofactor = new float3x3(math.cross(linear.c1, linear.c2), math.cross(linear.c2, linear.c0), math.cross(linear.c0, linear.c1));
            var largest = MaxAbs(cofactor);
            if (largest < MinNormalScale) return float3x3.identity;
            var factor = (math.determinant(linear) < 0f ? -1f : 1f) / largest;
            return new float3x3(cofactor.c0 * factor, cofactor.c1 * factor, cofactor.c2 * factor);
        }

        static bool IsOrthogonal(in float3x3 linear, float3 lengths)
        {
            if (math.cmin(lengths) < MinAxisLength) return false;
            var tolerance = OrthogonalTolerance;
            return math.abs(math.dot(linear.c0, linear.c1)) <= tolerance * lengths.x * lengths.y
                && math.abs(math.dot(linear.c1, linear.c2)) <= tolerance * lengths.y * lengths.z
                && math.abs(math.dot(linear.c2, linear.c0)) <= tolerance * lengths.z * lengths.x;
        }

        static bool SameShape(in float3x3 a, in float3x3 b)
        {
            var difference = MaxAbs(new float3x3(a.c0 - b.c0, a.c1 - b.c1, a.c2 - b.c2));
            return difference <= ShapeTolerance * math.max(MaxAbs(a), MaxAbs(b));
        }

        static float MaxAbs(in float3x3 matrix)
        {
            return math.cmax(math.max(math.abs(matrix.c0), math.max(math.abs(matrix.c1), math.abs(matrix.c2))));
        }

        static bool IsIdentity(in float3x3 matrix)
        {
            return math.all(matrix.c0 == new float3(1f, 0f, 0f)) && math.all(matrix.c1 == new float3(0f, 1f, 0f)) && math.all(matrix.c2 == new float3(0f, 0f, 1f));
        }
    }
}
