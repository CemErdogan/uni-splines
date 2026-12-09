using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public sealed partial class SplineObjects
    {
        [SerializeField, HideInInspector] List<GameObject> _spawned = new List<GameObject>();
        [SerializeField, HideInInspector] GameObject[] _spawnedFrom = Array.Empty<GameObject>();
        [SerializeField, HideInInspector] Iteration _spawnedIteration;
        [SerializeField, HideInInspector] uint _spawnedSeed;

        readonly List<GameObject> _live = new List<GameObject>();
        [NonSerialized] bool _adopted;

        public void Respawn()
        {
            DestroySpawned();
            Rebuild();
        }

        void SyncObjects()
        {
            ReleaseOrphans();
            if (_objectMethod == ObjectMethod.GetChildren)
            {
                _pending = 0;
                if (_spawned.Count > 0) DestroySpawned();
                if (_setChanged || _objects.Count != transform.childCount) RefreshObjects();
                return;
            }
            if (_spawned.Count > 0 && (!SignatureMatches() || HasMissingSpawned())) DestroySpawned();
            if (_spawned.Count == 0) StoreSignature();
            var target = TargetCount;
            while (_spawned.Count > target)
            {
                var last = _spawned.Count - 1;
                DestroyObject(_spawned[last]);
                _spawned.RemoveAt(last);
                _live.RemoveAt(last);
                _setChanged = true;
            }
            var missing = target - _spawned.Count;
            _pending = 0;
            if (missing > 0 && _delayedSpawn && Application.isPlaying)
            {
                _pending = missing;
            }
            else
            {
                for (var i = 0; i < missing; i++) Spawn(_spawned.Count);
                if (missing > 0) _setChanged = true;
            }
            if (_setChanged || _objects.Count != _spawned.Count) RefreshObjects();
        }

        Transform Spawn(int index)
        {
            var spawned = Instantiate(ChoosePrefab(index), transform, false);
            _spawned.Add(spawned);
            _live.Add(spawned);
            return spawned.transform;
        }

        void AdoptSpawned()
        {
            if (_adopted) return;
            _adopted = true;
            _live.Clear();
            _live.AddRange(_spawned);
        }

        void ReleaseOrphans()
        {
            AdoptSpawned();
            if (!SpawnedDiverged()) return;
            for (var i = 0; i < _live.Count; i++)
            {
                if (!_spawned.Contains(_live[i])) DestroyObject(_live[i]);
            }
            _live.Clear();
            _live.AddRange(_spawned);
        }

        void DestroySpawned()
        {
            ReleaseOrphans();
            for (var i = 0; i < _spawned.Count; i++) DestroyObject(_spawned[i]);
            _live.Clear();
            _spawned.Clear();
            _pending = 0;
            _setChanged = true;
        }

        static void DestroyObject(GameObject target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        bool SpawnedDiverged()
        {
            if (_live.Count != _spawned.Count) return true;
            for (var i = 0; i < _spawned.Count; i++)
            {
                if (!ReferenceEquals(_spawned[i], _live[i])) return true;
            }
            return false;
        }

        bool HasMissingSpawned()
        {
            for (var i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] == null) return true;
            }
            return false;
        }

        bool SignatureMatches()
        {
            if (_spawnedIteration != _iteration) return false;
            if (_iteration == Iteration.Random && _spawnedSeed != Seed) return false;
            if (_spawnedFrom.Length != _prefabs.Length) return false;
            for (var i = 0; i < _prefabs.Length; i++)
            {
                if (!ReferenceEquals(_spawnedFrom[i], _prefabs[i])) return false;
            }
            return true;
        }

        void StoreSignature()
        {
            _spawnedIteration = _iteration;
            _spawnedSeed = Seed;
            if (_spawnedFrom.Length != _prefabs.Length) _spawnedFrom = new GameObject[_prefabs.Length];
            Array.Copy(_prefabs, _spawnedFrom, _prefabs.Length);
        }

        bool HasPrefab()
        {
            for (var i = 0; i < _prefabs.Length; i++)
            {
                if (_prefabs[i] != null) return true;
            }
            return false;
        }

        GameObject ChoosePrefab(int index)
        {
            var available = 0;
            for (var i = 0; i < _prefabs.Length; i++)
            {
                if (_prefabs[i] != null) available++;
            }
            if (available == 0) return null;
            var pick = _iteration == Iteration.Ordered ? index % available : (int)(math.hash(new uint2(Seed, (uint)index)) % (uint)available);
            for (var i = 0; i < _prefabs.Length; i++)
            {
                if (_prefabs[i] == null) continue;
                if (pick == 0) return _prefabs[i];
                pick--;
            }
            return null;
        }
    }
}
