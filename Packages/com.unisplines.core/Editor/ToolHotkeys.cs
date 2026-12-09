using UnityEngine;

namespace UniSplines.Editor
{
    public static class ToolHotkeys
    {
        const EventModifiers Blocking = EventModifiers.Control | EventModifiers.Command | EventModifiers.Alt | EventModifiers.Shift;

        public static bool TryMap(KeyCode key, EventModifiers modifiers, SplineTool current, out SplineTool next)
        {
            next = current;
            if (current == SplineTool.None || (modifiers & Blocking) != 0) return false;
            SplineTool mapped;
            switch (key)
            {
                case KeyCode.W:
                    mapped = SplineTool.Move;
                    break;
                case KeyCode.E:
                    mapped = SplineTool.Rotate;
                    break;
                case KeyCode.R:
                    mapped = SplineTool.Scale;
                    break;
                case KeyCode.T:
                    mapped = SplineTool.Normal;
                    break;
                case KeyCode.Y:
                    mapped = SplineTool.Mirror;
                    break;
                default:
                    return false;
            }
            next = mapped == current ? SplineTool.Select : mapped;
            return true;
        }
    }
}
