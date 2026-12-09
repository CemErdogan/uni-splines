using System;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed class TerrainLeveler : IDisposable
    {
        TerrainData _data;
        float[,] _original;
        float[,] _levelled;
        NativeArray<float> _originalFlat;
        NativeArray<float> _heights;
        NativeArray<float> _mask;
        TerrainGrid _grid;

        public bool Previewing => _original != null;

        public TerrainGrid Grid => _grid;

        public NativeArray<float> Heights => _heights;

        public NativeArray<float> Mask => _mask;

        public bool HasResult => _heights.IsCreated;

        public void Level(TerrainData data, Vector3 position, LevelPaths paths, TerrainLevelSettings settings)
        {
            if (data == null) return;
            if (!ReferenceEquals(data, _data)) Revert();
            _data = data;
            if (_original == null || _original.GetLength(0) != data.heightmapResolution)
            {
                var resolution = data.heightmapResolution;
                _original = data.GetHeights(0, 0, resolution, resolution);
                _levelled = new float[resolution, resolution];
            }
            _grid = TerrainGrid.Of(data, position);
            Allocate(_grid.Count);
            TerrainLevel.ToFlat(_original, _originalFlat);
            TerrainLevel.Compute(_grid, _originalFlat, paths, settings, _heights, _mask);
            TerrainLevel.FromFlat(_heights, _levelled);
            data.SetHeights(0, 0, _levelled);
        }

        public void Apply()
        {
            if (_data == null || _original == null) return;
            _data.SetHeights(0, 0, _original);
            Undo.RegisterCompleteObjectUndo(_data, "Level Terrain");
            _data.SetHeights(0, 0, _levelled);
            EditorUtility.SetDirty(_data);
            _original = null;
        }

        public void Revert()
        {
            if (_data != null && _original != null) _data.SetHeights(0, 0, _original);
            _original = null;
        }

        public void Dispose()
        {
            Revert();
            _data = null;
            Release();
        }

        void Allocate(int count)
        {
            if (_heights.IsCreated && _heights.Length == count) return;
            Release();
            _originalFlat = new NativeArray<float>(count, Allocator.Persistent);
            _heights = new NativeArray<float>(count, Allocator.Persistent);
            _mask = new NativeArray<float>(count, Allocator.Persistent);
        }

        void Release()
        {
            if (_originalFlat.IsCreated) _originalFlat.Dispose();
            if (_heights.IsCreated) _heights.Dispose();
            if (_mask.IsCreated) _mask.Dispose();
        }
    }
}
