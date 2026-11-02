using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers
{
    public enum RefugeService { Contracts, Smith, Record, Training }
    public enum PracticeStep { Movement, TargetLock, LightHit, Dodge, Heal, Complete }

    public sealed class ExpeditionScene : MonoBehaviour
    {
        public bool IsRefuge;
        public Transform HunterSpawn;
        public Transform BossSpawn;
        public Transform DummySpawn;
        public Transform EmitterSpawn;
        public Transform TrainingFocus;
        public Transform PracticeSpawn;
        public BoxCollider Threshold;
        public BoxCollider ArenaGate;

        public static ExpeditionScene RequireContext(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("The requested expedition scene has not finished loading.");
            var contexts = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ExpeditionScene>(true)).ToArray();
            if (contexts.Length != 1 || !contexts[0].isActiveAndEnabled || contexts[0].HunterSpawn == null)
                throw new InvalidOperationException("The loaded expedition scene requires one active spawn context: " + scene.path);
            return contexts[0];
        }

        public bool IsAtThreshold(Vector3 position) => !IsRefuge && Threshold.bounds.Contains(position + Vector3.up);
    }
}
