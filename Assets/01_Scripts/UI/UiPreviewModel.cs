using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ContractSlayers
{
    public sealed class UiPreviewModel : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private AnimationClip idle;
        [SerializeField] private Transform idleMotion;
        [SerializeField] private Renderer[] sword, shield, armor, gauntlets;
        [SerializeField] private GameObject amulet;
        private PlayableGraph graph;
        private AnimationClipPlayable clip;
        private float animationTime;
        private Quaternion stationaryRotation;
        private bool stationaryPoseCached;

        internal void Pose(float step)
        {
            animationTime += step;
            if (idleMotion != null)
            {
                if (!stationaryPoseCached)
                {
                    stationaryPoseCached = true;
                    stationaryRotation = idleMotion.localRotation;
                }
                idleMotion.localRotation = stationaryRotation * Quaternion.Euler(Mathf.Sin(animationTime * 1.3f) * 1.8f, 0, 0);
            }
            if (animator == null || idle == null || idle.length <= 0) return;
            if (!graph.IsValid())
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                graph = PlayableGraph.Create("Preview idle");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                clip = AnimationClipPlayable.Create(graph, idle);
                clip.SetApplyFootIK(false);
                var output = AnimationPlayableOutput.Create(graph, "Idle", animator);
                output.SetSourcePlayable(clip);
                graph.Play();
            }
            animationTime %= idle.length;
            clip.SetTime(animationTime);
            graph.Evaluate(0);
        }

        internal void Equip(RoomMember gear)
        {
            Tint(sword, gear.AshSword, new Color(1f, .51f, .31f));
            Tint(shield, gear.MonolithShield, new Color(.57f, .84f, 1f));
            Tint(armor, gear.RuinArmor, new Color(.84f, .68f, .96f));
            Tint(gauntlets, gear.CryptGauntlets, new Color(.72f, .85f, .89f));
            if (amulet != null) amulet.SetActive(gear.HeathAmulet);
        }

        internal static void Tint(Renderer[] parts, bool tinted, Color tint)
        {
            if (parts == null) return;
            var properties = new MaterialPropertyBlock();
            foreach (var part in parts)
            {
                if (part == null) continue;
                var shared = part.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    var material = shared[i];
                    if (material == null || !material.HasProperty("_BaseColor")) continue;
                    properties.Clear();
                    if (tinted) properties.SetColor("_BaseColor", material.GetColor("_BaseColor") * tint);
                    part.SetPropertyBlock(properties, i);
                }
            }
        }

        internal void ReleasePose()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        private void OnDestroy() => ReleasePose();
    }
}
