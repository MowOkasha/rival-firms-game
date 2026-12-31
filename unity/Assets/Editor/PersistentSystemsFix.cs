#if UNITY_EDITOR
using System;
using System.Linq;
using Mirror;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RivalFirms.Editor
{
    /// <summary>
    /// Music, ambience and the home screen stay alive between matches. Each needs an object of its own:
    /// on a shared one they get switched off, or removed, together with whatever else is there.
    /// </summary>
    public static class PersistentSystemsFix
    {
        [MenuItem("Rival Firms/Fix Persistent Systems (Menu, Music)")]
        public static string RunOnActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            string result = Separate(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"{scene.name}: {result}";
        }

        public static string Separate(Scene scene)
        {
            string moved = string.Empty;
            foreach (Type type in new[] { typeof(GameMusicManager), typeof(SplashAndTitleScreenUI), typeof(OfficeAmbienceAndFoleyManager) })
            {
                foreach (Component component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren(type, true)).ToArray())
                {
                    GameObject host = component.gameObject;
                    bool alone = host.transform.parent == null
                        && host.transform.childCount == 0
                        && host.GetComponents<Component>().All(c => c is Transform || c is AudioSource || c == component);
                    if (alone)
                    {
                        continue;
                    }

                    GameObject own = new GameObject(type.Name);
                    SceneManager.MoveGameObjectToScene(own, scene);
                    EditorUtility.CopySerialized(component, own.AddComponent(type));
                    moved += $"{type.Name} (was on {host.name}: {string.Join(", ", host.GetComponents<Component>().Select(c => c.GetType().Name))}); ";
                    UnityEngine.Object.DestroyImmediate(component);
                }
            }

            return moved.Length == 0 ? "nothing to move" : moved;
        }
    }
}
#endif
