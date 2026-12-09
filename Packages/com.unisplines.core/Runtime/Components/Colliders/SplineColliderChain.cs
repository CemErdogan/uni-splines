using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public abstract unsafe class SplineColliderChain<TCollider> : SplineConsumer where TCollider : Collider
    {
        const string ChildName = "Spline Collider";
        const float MinScale = 1e-6f;

        [SerializeField] int _spacing = 1;
        [SerializeField] bool _isTrigger;
        [SerializeField] PhysicsMaterial _material;
        [SerializeField] int _layer;

        readonly List<TCollider> _pool = new List<TCollider>();
        readonly List<Transform> _transforms = new List<Transform>();
        NativeList<ChainPose> _poses;
        int _active;
        bool _settingsChanged;

#if UNITY_EDITOR
        internal static int CreatedCount;
#endif

        public int Spacing
        {
            get => _spacing;
            set
            {
                value = math.max(value, 1);
                if (_spacing == value) return;
                _spacing = value;
                Rebuild();
            }
        }

        public bool IsTrigger
        {
            get => _isTrigger;
            set
            {
                if (_isTrigger == value) return;
                _isTrigger = value;
                SettingsChanged();
            }
        }

        public PhysicsMaterial Material
        {
            get => _material;
            set
            {
                if (_material == value) return;
                _material = value;
                SettingsChanged();
            }
        }

        public int Layer
        {
            get => _layer;
            set
            {
                value = math.clamp(value, 0, 31);
                if (_layer == value) return;
                _layer = value;
                SettingsChanged();
            }
        }

        public int ColliderCount => _active;

        public TCollider GetCollider(int index)
        {
            return (uint)index < (uint)_active ? _pool[index] : null;
        }

        protected abstract void Shape(TCollider collider, float length, float size);

        protected override void OnEnable()
        {
            _poses = new NativeList<ChainPose>(0, Allocator.Persistent);
            Rebuild();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_poses.IsCreated) _poses.Dispose();
            if (Application.isPlaying || gameObject.activeInHierarchy) DestroyPool();
        }

        protected virtual void OnDestroy()
        {
            DestroyPool();
        }

        protected override void OnValidate()
        {
            _spacing = math.max(_spacing, 1);
            _layer = math.clamp(_layer, 0, 31);
            _settingsChanged = true;
            base.OnValidate();
        }

        protected override void Build()
        {
            if (!_poses.IsCreated) return;
            var samples = Samples;
            var count = ChainPoses.Count(samples.Length, _spacing);
            _poses.ResizeUninitialized(count);
            if (count > 0) ChainPoses.Build((CurveSample*)samples.GetUnsafeReadOnlyPtr(), samples.Length, _spacing, _poses.GetUnsafePtr(), count);
            while (_pool.Count < count) Create();
            if (_settingsChanged)
            {
                _settingsChanged = false;
                for (var i = 0; i < _pool.Count; i++) ApplySettings(_pool[i]);
            }
            var compensation = Compensation(transform.lossyScale);
            for (var i = 0; i < count; i++)
            {
                var pose = _poses[i];
                _transforms[i].localScale = compensation;
                _transforms[i].SetPositionAndRotation(pose.Position, pose.Rotation);
                Shape(_pool[i], pose.Length, pose.Size);
            }
            for (var i = count; i < _active; i++) _pool[i].gameObject.SetActive(false);
            for (var i = _active; i < count; i++) _pool[i].gameObject.SetActive(true);
            _active = count;
        }

        static Vector3 Compensation(Vector3 scale)
        {
            var volume = scale.x * scale.y * scale.z;
            var uniform = math.sign(volume) * math.pow(math.abs(volume), 1f / 3f);
            return Vector3.one * (math.abs(uniform) < MinScale ? 1f : 1f / uniform);
        }

        void SettingsChanged()
        {
            _settingsChanged = true;
            Rebuild();
        }

        void Create()
        {
            var child = new GameObject(ChildName);
            child.hideFlags = HideFlags.DontSave;
            child.SetActive(false);
            var childTransform = child.transform;
            childTransform.SetParent(transform, false);
            var collider = child.AddComponent<TCollider>();
            ApplySettings(collider);
            _pool.Add(collider);
            _transforms.Add(childTransform);
#if UNITY_EDITOR
            CreatedCount++;
#endif
        }

        void ApplySettings(TCollider collider)
        {
            collider.isTrigger = _isTrigger;
            collider.sharedMaterial = _material;
            collider.gameObject.layer = _layer;
        }

        void DestroyPool()
        {
            for (var i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] == null) continue;
                var child = _pool[i].gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            _pool.Clear();
            _transforms.Clear();
            _active = 0;
        }
    }
}
