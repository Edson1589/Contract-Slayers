using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContractSlayers
{
    public enum RefugeService { Contracts, Smith, Record, Training, Preparation }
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

        public bool CrossesThreshold(Vector3 origin, Vector3 destination)
        {
            if (IsRefuge) return false;
            Vector3 offset = destination - origin;
            float distance = offset.magnitude;
            return distance > .001f && Threshold.bounds.IntersectRay(new Ray(origin + Vector3.up, offset / distance), out var entry) &&
                entry <= distance;
        }

        public bool AreHuntersInsideArena(IReadOnlyList<Vector3> positions)
        {
            if (positions.Count == 0) return false;
            // A hunter may already be beyond the thin trigger while waiting for the others.
            foreach (var position in positions)
                if (!IsInsideArena(position)) return false;
            return true;
        }

        internal bool IsInsideArena(Vector3 position, float clearance = 0)
        {
            if (IsRefuge) return false;
            Vector3 entrance = Threshold.bounds.center;
            Vector3 inward = Vector3.ProjectOnPlane(entrance - HunterSpawn.position, Vector3.up);
            return inward.sqrMagnitude > Mathf.Epsilon && Vector3.Dot(position - entrance, inward) >= clearance * inward.magnitude;
        }
    }
}
