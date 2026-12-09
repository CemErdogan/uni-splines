using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UniSplines.Editor
{
    static class SplineMenu
    {
        const int Priority = 10;

        [MenuItem("GameObject/UniSplines/Spline", false, Priority)]
        static void CreateSpline(MenuCommand command)
        {
            var gameObject = Create("Spline", command);
            var container = gameObject.AddComponent<SplineContainer>();
            SplinePreferences.ApplyDefaults(container);
            if (SplinePreferences.StartInCreateMode) SplineEditState.Tool = SplineTool.Create;
            Selection.activeGameObject = gameObject;
        }

        [MenuItem("GameObject/UniSplines/Spline Node", false, Priority + 1)]
        static void CreateNode(MenuCommand command)
        {
            var gameObject = Create("Spline Node", command);
            gameObject.AddComponent<SplineNode>();
            Selection.activeGameObject = gameObject;
        }

        static GameObject Create(string name, MenuCommand command)
        {
            var gameObject = new GameObject(name);
            var parent = command.context as GameObject;
            if (parent != null) GameObjectUtility.SetParentAndAlign(gameObject, parent);
            else
            {
                StageUtility.PlaceGameObjectInCurrentStage(gameObject);
                PlaceInView(gameObject);
            }
            GameObjectUtility.EnsureUniqueNameForSibling(gameObject);
            Undo.RegisterCreatedObjectUndo(gameObject, "Create " + name);
            return gameObject;
        }

        static void PlaceInView(GameObject gameObject)
        {
            var view = SceneView.lastActiveSceneView;
            if (view != null) gameObject.transform.position = view.pivot;
        }
    }
}
