using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public abstract unsafe partial class SplineConsumer
    {
        [SerializeField] OffsetModifier _offsetModifier;
        [SerializeField] RotationModifier _rotationModifier;
        [SerializeField] ColorModifier _colorModifier;
        [SerializeField] SizeModifier _sizeModifier;

        NativeList<OffsetKey> _offsetKeys;
        NativeList<RotationData> _rotationKeys;
        NativeList<ColorKey> _colorKeys;
        NativeList<SizeKey> _sizeKeys;
        ModifierSet* _view;
        int _targetCount;
        bool _modifiersSynced;

        public OffsetModifier OffsetModifier
        {
            get
            {
                if (_offsetModifier == null) _offsetModifier = new OffsetModifier { Owner = this, Changed = false };
                return _offsetModifier;
            }
        }

        public RotationModifier RotationModifier
        {
            get
            {
                if (_rotationModifier == null) _rotationModifier = new RotationModifier { Owner = this, Changed = false };
                return _rotationModifier;
            }
        }

        public ColorModifier ColorModifier
        {
            get
            {
                if (_colorModifier == null) _colorModifier = new ColorModifier { Owner = this, Changed = false };
                return _colorModifier;
            }
        }

        public SizeModifier SizeModifier
        {
            get
            {
                if (_sizeModifier == null) _sizeModifier = new SizeModifier { Owner = this, Changed = false };
                return _sizeModifier;
            }
        }

        public void ModifySample(ref CurveSample sample)
        {
            if (!_enabled) return;
            if (SyncModifiers()) MarkDirty();
            if (_view == null || _view->IsEmpty) return;
            fixed (CurveSample* pointer = &sample)
            {
                UserSampleBuilder.Modify(pointer, 1, *_view);
            }
        }

        internal ModifierSet* ModifierView => _view;

        internal bool HasModifierTargets => _targetCount > 0;

        internal bool HasModifiers => HasKeys(_offsetModifier) || HasKeys(_rotationModifier) || HasKeys(_sizeModifier) || HasKeys(_colorModifier);

        internal bool IsEnabled => _enabled;

        ModifierSet Modifiers => new ModifierSet
        {
            Offsets = _offsetKeys.IsCreated ? _offsetKeys.GetUnsafeReadOnlyPtr() : null,
            OffsetCount = _offsetKeys.IsCreated ? _offsetKeys.Length : 0,
            OffsetBlend = BlendOf(_offsetModifier),
            Rotations = _rotationKeys.IsCreated ? _rotationKeys.GetUnsafeReadOnlyPtr() : null,
            RotationCount = _rotationKeys.IsCreated ? _rotationKeys.Length : 0,
            RotationBlend = BlendOf(_rotationModifier),
            Colors = _colorKeys.IsCreated ? _colorKeys.GetUnsafeReadOnlyPtr() : null,
            ColorCount = _colorKeys.IsCreated ? _colorKeys.Length : 0,
            ColorBlend = BlendOf(_colorModifier),
            Sizes = _sizeKeys.IsCreated ? _sizeKeys.GetUnsafeReadOnlyPtr() : null,
            SizeCount = _sizeKeys.IsCreated ? _sizeKeys.Length : 0,
            SizeBlend = BlendOf(_sizeModifier)
        };

        internal static bool HasKeys<TKey>(ModifierGroup<TKey> group) where TKey : struct
        {
            return group != null && group.KeyCount != 0;
        }

        internal static bool IsChanged<TKey>(ModifierGroup<TKey> group) where TKey : struct
        {
            return group != null && group.Changed;
        }

        internal static float BlendOf<TKey>(ModifierGroup<TKey> group) where TKey : struct
        {
            return group != null ? group.Blend : 1f;
        }

        internal static void MarkChanged<TKey>(ModifierGroup<TKey> group) where TKey : struct
        {
            if (group != null) group.Changed = true;
        }

        void AllocateModifiers()
        {
            if (_offsetModifier != null) _offsetModifier.Owner = this;
            if (_rotationModifier != null) _rotationModifier.Owner = this;
            if (_colorModifier != null) _colorModifier.Owner = this;
            if (_sizeModifier != null) _sizeModifier.Owner = this;
            var pending = !_modifiersSynced || IsChanged(_offsetModifier) || IsChanged(_rotationModifier) || IsChanged(_colorModifier) || IsChanged(_sizeModifier);
            _modifiersSynced = true;
            MarkModifiersChanged();
            SyncModifiers();
            if (pending && _autoRebuild) _dirty = true;
        }

        void RefreshView()
        {
            var modifiers = Modifiers;
            if (_view == null)
            {
                if (modifiers.IsEmpty) return;
                _view = (ModifierSet*)UnsafeUtility.Malloc(sizeof(ModifierSet), UnsafeUtility.AlignOf<ModifierSet>(), Allocator.Persistent);
            }
            *_view = modifiers;
        }

        void DisposeModifiers()
        {
            if (_offsetKeys.IsCreated) _offsetKeys.Dispose();
            if (_rotationKeys.IsCreated) _rotationKeys.Dispose();
            if (_colorKeys.IsCreated) _colorKeys.Dispose();
            if (_sizeKeys.IsCreated) _sizeKeys.Dispose();
            if (_view != null) UnsafeUtility.Free(_view, Allocator.Persistent);
            _view = null;
            _targetCount = 0;
        }

        void MarkModifiersChanged()
        {
            MarkChanged(_offsetModifier);
            MarkChanged(_rotationModifier);
            MarkChanged(_colorModifier);
            MarkChanged(_sizeModifier);
        }

        bool SyncModifiers()
        {
            if (!_enabled) return false;
            var changed = false;
            if (IsChanged(_offsetModifier))
            {
                Upload(_offsetModifier, ref _offsetKeys);
                changed = true;
            }
            if (IsChanged(_colorModifier))
            {
                Upload(_colorModifier, ref _colorKeys);
                changed = true;
            }
            if (IsChanged(_sizeModifier))
            {
                Upload(_sizeModifier, ref _sizeKeys);
                changed = true;
            }
            if (IsChanged(_rotationModifier))
            {
                UploadRotations();
                changed = true;
            }
            else if (_targetCount > 0 && TargetsMoved())
            {
                changed = true;
            }
            if (changed) RefreshView();
            return changed;
        }

        internal static void Upload<TKey>(ModifierGroup<TKey> group, ref NativeList<TKey> destination) where TKey : unmanaged
        {
            group.Changed = false;
            var keys = group.Keys;
            if (!destination.IsCreated)
            {
                if (keys.Length == 0) return;
                destination = new NativeList<TKey>(keys.Length, Allocator.Persistent);
            }
            destination.ResizeUninitialized(keys.Length);
            if (keys.Length > 0) NativeArray<TKey>.Copy(keys, destination.AsArray(), keys.Length);
        }

        void UploadRotations()
        {
            _rotationModifier.Changed = false;
            var keys = _rotationModifier.Keys;
            _targetCount = 0;
            if (!_rotationKeys.IsCreated)
            {
                if (keys.Length == 0) return;
                _rotationKeys = new NativeList<RotationData>(keys.Length, Allocator.Persistent);
            }
            _rotationKeys.ResizeUninitialized(keys.Length);
            var data = _rotationKeys.GetUnsafePtr();
            for (var i = 0; i < keys.Length; i++)
            {
                var target = keys[i].Target;
                var hasTarget = target != null;
                if (hasTarget) _targetCount++;
                data[i] = new RotationData
                {
                    Region = keys[i].Region,
                    Rotation = keys[i].Rotation,
                    Target = hasTarget ? (float3)target.position : float3.zero,
                    HasTarget = hasTarget ? 1 : 0
                };
            }
        }

        bool TargetsMoved()
        {
            var keys = _rotationModifier.Keys;
            var data = _rotationKeys.GetUnsafePtr();
            var count = math.min(keys.Length, _rotationKeys.Length);
            var moved = false;
            for (var i = 0; i < count; i++)
            {
                if (data[i].HasTarget == 0) continue;
                var target = keys[i].Target;
                if (target == null)
                {
                    data[i].HasTarget = 0;
                    _targetCount--;
                    moved = true;
                    continue;
                }
                float3 position = target.position;
                if (math.all(position == data[i].Target)) continue;
                data[i].Target = position;
                moved = true;
            }
            return moved;
        }
    }
}
