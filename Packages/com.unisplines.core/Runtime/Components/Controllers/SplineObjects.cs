using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Jobs;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Objects")]
    public sealed partial class SplineObjects : SplinePlacement
    {
        [SerializeField] ObjectMethod _objectMethod = ObjectMethod.Instantiate;
        [SerializeField] GameObject[] _prefabs = Array.Empty<GameObject>();
        [SerializeField] Iteration _iteration = Iteration.Ordered;
        [SerializeField] bool _delayedSpawn;
        [SerializeField] float _spawnDelay = 0.05f;

        readonly List<Transform> _objects = new List<Transform>();
        readonly List<bool> _shown = new List<bool>();
        TransformAccessArray _access;
        bool _setChanged = true;
        int _pending;
        float _spawnTimer;

        public ObjectMethod ObjectMethod
        {
            get => _objectMethod;
            set
            {
                if (_objectMethod == value) return;
                _objectMethod = value;
                _setChanged = true;
                Rebuild();
            }
        }

        public GameObject[] Prefabs
        {
            get => _prefabs;
            set
            {
                _prefabs = value ?? Array.Empty<GameObject>();
                Rebuild();
            }
        }

        public Iteration Iteration
        {
            get => _iteration;
            set
            {
                if (_iteration == value) return;
                _iteration = value;
                Rebuild();
            }
        }

        public bool DelayedSpawn
        {
            get => _delayedSpawn;
            set
            {
                if (_delayedSpawn == value) return;
                _delayedSpawn = value;
                Rebuild();
            }
        }

        public float SpawnDelay
        {
            get => _spawnDelay;
            set => _spawnDelay = math.max(value, 0f);
        }

        public int ObjectCount => _objects.Count;

        public int PendingSpawns => _pending;

        public Transform GetObject(int index)
        {
            return (uint)index < (uint)_objects.Count ? _objects[index] : null;
        }

        protected override int TargetCount
        {
            get
            {
                if (_objectMethod == ObjectMethod.GetChildren) return _objects.Count;
                return HasPrefab() ? base.TargetCount : 0;
            }
        }

        protected override bool RunsEveryTick => _pending > 0;

        protected override void OnEnable()
        {
            _setChanged = true;
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_access.isCreated) _access.Dispose();
            _objects.Clear();
            _shown.Clear();
            _setChanged = true;
            _pending = 0;
        }

        protected override void OnValidate()
        {
            _spawnDelay = math.max(_spawnDelay, 0f);
            if (_prefabs == null) _prefabs = Array.Empty<GameObject>();
            _setChanged = true;
            base.OnValidate();
        }

        void OnDestroy()
        {
            DestroySpawned();
        }

        void OnTransformChildrenChanged()
        {
            if (_objectMethod != ObjectMethod.GetChildren) return;
            _setChanged = true;
            Rebuild();
        }

        protected override void Build()
        {
            SyncObjects();
            UpdatePoses();
            ApplyPoses();
        }

        internal unsafe void UpdatePoses()
        {
            ComputePoses(TargetCount, null, float3.zero, float3.zero, out _);
        }

        protected override void Run()
        {
            if (_pending <= 0 || !Application.isPlaying) return;
            var due = 1;
            if (_spawnDelay > 0f)
            {
                _spawnTimer += Time.deltaTime;
                due = (int)(_spawnTimer / _spawnDelay);
                if (due <= 0) return;
                _spawnTimer -= due * _spawnDelay;
            }
            due = math.min(due, _pending);
            for (var i = 0; i < due; i++) AppendObject(Spawn(_spawned.Count));
            _pending -= due;
            ApplyPoses();
        }

        internal void ApplyPoses()
        {
            var poses = Poses;
            var count = math.min(_objects.Count, PoseCount);
            for (var i = 0; i < count; i++)
            {
                var shown = poses[i].Visible;
                if (_shown[i] == shown) continue;
                _shown[i] = shown;
                _objects[i].gameObject.SetActive(shown);
            }
            if (count == 0 || !_access.isCreated) return;
            new PoseWriteJob { Poses = poses }.Schedule(_access).Complete();
        }

        void RefreshObjects()
        {
            _setChanged = false;
            _objects.Clear();
            _shown.Clear();
            if (_access.isCreated) _access.Dispose();
            if (_objectMethod == ObjectMethod.GetChildren)
            {
                var parent = transform;
                var count = parent.childCount;
                _access = new TransformAccessArray(math.max(count, 1));
                for (var i = 0; i < count; i++) AppendObject(parent.GetChild(i));
                return;
            }
            _access = new TransformAccessArray(math.max(_spawned.Count, 1));
            for (var i = 0; i < _spawned.Count; i++) AppendObject(_spawned[i].transform);
        }

        void AppendObject(Transform target)
        {
            _objects.Add(target);
            _shown.Add(target.gameObject.activeSelf);
            if (_access.isCreated) _access.Add(target);
        }
    }
}
