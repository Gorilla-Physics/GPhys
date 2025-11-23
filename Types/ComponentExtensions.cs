using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public static class ComponentExtensions
    {
        public static T GetOrAddComponent<T>(this GameObject obj) where T : Component
        {
            T component = obj.GetComponent<T>();
            if (component == null)
            {
                component = obj.AddComponent<T>();
            }
            return component;
        }

        public static Dictionary<MonoBehaviour, List<Transform>> _cachedChildTransforms = new Dictionary<MonoBehaviour, List<Transform>>();
        public static Dictionary<MonoBehaviour, List<Coroutine>> _delayedActions
                = new Dictionary<MonoBehaviour, List<Coroutine>>();

        public static void DelayedAction(this MonoBehaviour mb, float delaySeconds, Action action)
        {
            if (!_delayedActions.TryGetValue(mb, out var list))
            {
                list = new List<Coroutine>();
                _delayedActions[mb] = list;
            }

            Coroutine c = mb.StartCoroutine(DelayedActionCoroutine(mb, delaySeconds, action));
            list.Add(c);
        }

        public static void StopDelayedActions(this MonoBehaviour mb)
        {
            if (_delayedActions.TryGetValue(mb, out var list))
            {
                foreach (var c in list)
                    mb.StopCoroutine(c);

                _delayedActions.Remove(mb);
            }
        }

        private static IEnumerator DelayedActionCoroutine(MonoBehaviour mb, float delaySeconds, Action action)
        {
            yield return new WaitForSeconds(delaySeconds);
            action?.Invoke();

            if (_delayedActions.TryGetValue(mb, out var list))
            {
                list.RemoveAll(x => x == null);
                if (list.Count == 0)
                    _delayedActions.Remove(mb);
            }
        }

        public static Transform FindBone(this MonoBehaviour mb, string name, Transform targ = null)
        {
            if (!_cachedChildTransforms.TryGetValue(mb, out var boneSearchList))
            {
                boneSearchList = new List<Transform>();
                _cachedChildTransforms.Add(mb, boneSearchList);
            }

            boneSearchList.Clear();
            var root = targ == null ? mb.transform : targ;
            boneSearchList.Add(root);

            while (boneSearchList.Count > 0)
            {
                var current = boneSearchList[boneSearchList.Count - 1];
                boneSearchList.RemoveAt(boneSearchList.Count - 1);

                if (current.name == name)
                    return current;

                for (int i = 0; i < current.childCount; i++)
                    boneSearchList.Add(current.GetChild(i));
            }

            return null;
        }
    }
}
