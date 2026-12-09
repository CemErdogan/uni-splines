using System.Collections.Generic;

namespace UniSplines
{
    public abstract partial class SplinePlacement
    {
        static readonly List<SplinePlacement> Registered = new List<SplinePlacement>();

        [System.NonSerialized] int _registeredIndex = -1;
        uint _offsetRuleVersion;
        uint _rotationRuleVersion;
        uint _scaleRuleVersion;

        internal static void RuleChanged(PlacementRule rule)
        {
            for (var i = 0; i < Registered.Count; i++)
            {
                var placement = Registered[i];
                if (placement.Uses(rule) && placement.RulesChanged()) placement.Rebuild();
            }
        }

        void Register()
        {
            if (_registeredIndex >= 0) return;
            _registeredIndex = Registered.Count;
            Registered.Add(this);
        }

        void Unregister()
        {
            if (_registeredIndex < 0) return;
            var last = Registered.Count - 1;
            var moved = Registered[last];
            Registered[_registeredIndex] = moved;
            moved._registeredIndex = _registeredIndex;
            Registered.RemoveAt(last);
            _registeredIndex = -1;
        }

        bool Uses(PlacementRule rule)
        {
            return ReferenceEquals(_offsetRule, rule) || ReferenceEquals(_rotationRule, rule) || ReferenceEquals(_scaleRule, rule);
        }

        bool RulesChanged()
        {
            return VersionOf(_offsetRule) != _offsetRuleVersion || VersionOf(_rotationRule) != _rotationRuleVersion || VersionOf(_scaleRule) != _scaleRuleVersion;
        }

        void RecordRuleVersions()
        {
            _offsetRuleVersion = VersionOf(_offsetRule);
            _rotationRuleVersion = VersionOf(_rotationRule);
            _scaleRuleVersion = VersionOf(_scaleRule);
        }

        static uint VersionOf(PlacementRule rule)
        {
            return ReferenceEquals(rule, null) ? 0u : rule.Version;
        }
    }
}
