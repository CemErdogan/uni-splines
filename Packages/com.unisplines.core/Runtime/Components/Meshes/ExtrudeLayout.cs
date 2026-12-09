using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class ExtrudeLayout
    {
        [BurstCompile]
        public static void BuildBlocks([NoAlias] ExtrudeCopy* copies, int copyCount, [NoAlias] SourceMeshRange* ranges, [NoAlias] SourceMeshPart* parts, [NoAlias] UnsafeList<ExtrudeBlock>* blocks, [NoAlias] UnsafeList<int>* starts, out int indexCount)
        {
            blocks->Clear();
            starts->Clear();
            indexCount = 0;
            var maxId = -1;
            for (var c = 0; c < copyCount; c++)
            {
                var range = ranges[copies[c].Source];
                for (var p = 0; p < range.PartCount; p++)
                {
                    var part = parts[range.PartStart + p];
                    if (Includes(copies[c], part)) maxId = math.max(maxId, MaterialOf(copies[c], part));
                }
            }
            for (var id = 0; id <= maxId; id++)
            {
                starts->Add(indexCount);
                for (var c = 0; c < copyCount; c++)
                {
                    var range = ranges[copies[c].Source];
                    for (var p = 0; p < range.PartCount; p++)
                    {
                        var part = parts[range.PartStart + p];
                        if (!Includes(copies[c], part) || MaterialOf(copies[c], part) != id) continue;
                        blocks->Add(new ExtrudeBlock { Copy = c, SourceIndexStart = part.IndexStart, IndexCount = part.IndexCount, OutputStart = indexCount });
                        indexCount += part.IndexCount;
                    }
                }
            }
        }

        static bool Includes(in ExtrudeCopy copy, in SourceMeshPart part)
        {
            if (part.IndexCount <= 0) return false;
            if (part.Kind == SourceMeshPart.StartCap) return copy.First != 0 || copy.Type == ExtrudeType.Place;
            if (part.Kind == SourceMeshPart.EndCap) return copy.Last != 0 || copy.Type == ExtrudeType.Place;
            return true;
        }

        static int MaterialOf(in ExtrudeCopy copy, in SourceMeshPart part)
        {
            return copy.MaterialId >= 0 ? copy.MaterialId : part.MaterialId;
        }
    }
}
