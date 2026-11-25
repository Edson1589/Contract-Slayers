using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public enum UiSound { Hover, Click, Confirm, Cancel, Open, Close, Contract, Purchase, Reward, Error, Locked, Damage, Stamina, Notice, Count }

    [DisallowMultipleComponent]
    public sealed class UiFeedback : MonoBehaviour
    {
        [SerializeField] private TrialSession session;
        [SerializeField] private AudioClip[] clips;
        [SerializeField] private AudioSource[] voices;
        [SerializeField] private CanvasGroup notification;
        [SerializeField] private TMP_Text notificationText;
        [SerializeField] private UnityEngine.UI.Image notificationAccent;
        [SerializeField] private UiBurstGraphic notificationBurst;
        private readonly float[] nextSound = new float[(int)UiSound.Count];
        private readonly HashSet<string> rewards = new HashSet<string>();
        private readonly UiSound[] activeCue = new UiSound[3];
        private Sequence noticeTween;
        private HunterController observedHunter;
        private BossController observedBoss;
        private int phase;
        private int charges;
        private HunterLifeState life;
        private bool abilityCooling;
        private bool watchingConnection;
        private const string ReducedMotionKey = "ContractSlayers.Ui.ReducedMotion";
        private static bool? reducedMotion;
        public static bool ReducedMotion
        {
            get
            {
                if (!reducedMotion.HasValue) reducedMotion = PlayerPrefs.GetInt(ReducedMotionKey) != 0;
                return reducedMotion.Value;
            }
        }
        public static readonly Color Gold = UiPalette.Gold;
        public static readonly Color Red = new Color(.82f, .30f, .32f);
        public float Volume => session != null ? Mathf.Clamp01(session.Options.InterfaceVolume) : .75f;

        public static void SetReducedMotion(bool value)
        {
            if (ReducedMotion == value) return;
            reducedMotion = value;
            PlayerPrefs.SetInt(ReducedMotionKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }

        public bool AcceptSound(UiSound cue, float time)
        {
            int index = (int)cue;
            if (index < 0 || index >= nextSound.Length || time < nextSound[index]) return false;
            nextSound[index] = time + (cue == UiSound.Hover ? .07f : cue == UiSound.Damage || cue == UiSound.Stamina ? .6f : .15f);
            return true;
        }

        public void Play(UiSound cue)
        {
            if (!Application.isPlaying || !AcceptSound(cue, Time.unscaledTime)) return;
            int index = (int)cue;
            if (clips == null || index >= clips.Length || clips[index] == null || voices == null || voices.Length != 3) return;
            int channel = cue == UiSound.Hover ? 0 : cue == UiSound.Click || cue == UiSound.Confirm || cue == UiSound.Cancel || cue == UiSound.Contract || cue == UiSound.Open || cue == UiSound.Close ? 1 : 2;
            var voice = voices[channel];
            if (channel == 2 && voice.isPlaying && Priority(activeCue[channel]) > Priority(cue)) return;
            voice.Stop();
            activeCue[channel] = cue;
            voice.clip = clips[index];
            voice.volume = Volume * Gain(cue);
            voice.Play();
        }

        private static float Gain(UiSound cue) => cue == UiSound.Hover ? .16f : cue == UiSound.Reward ? .5f :
            cue == UiSound.Damage || cue == UiSound.Stamina ? .15f : .32f;
        private static int Priority(UiSound cue) => cue == UiSound.Reward || cue == UiSound.Error || cue == UiSound.Locked ? 3 : cue == UiSound.Notice ? 2 : 1;

        public void Notify(UiSound cue, string message)
        {
            Play(cue);
            if (notification == null) return;
            notificationText.text = message;
            notificationAccent.color = cue == UiSound.Error || cue == UiSound.Locked ? Red :
                cue == UiSound.Notice ? UiSurfaceEffect.Accent(UiSurfaceEffect.Style.Frost) : Gold;
            noticeTween?.Kill();
            notification.gameObject.SetActive(true);
            notification.alpha = 0;
            notification.transform.localScale = Vector3.one * (ReducedMotion ? 1 : .99f);
            noticeTween = DOTween.Sequence().SetUpdate(true).SetTarget(this).SetAutoKill(false).Pause();
            noticeTween.Append(notification.DOFade(1, .15f))
                .Join(notification.transform.DOScale(1, .15f).SetEase(Ease.OutCubic))
                .AppendInterval(2.15f).Append(notification.DOFade(0, .3f));
            notificationBurst.Emit(notificationAccent.color, cue);
        }

        public bool ShowReward(RewardReceipt receipt)
        {
            // A saved receipt may be rendered many times, including after a save retry.
            if (receipt == null || string.IsNullOrEmpty(receipt.RewardId) || !rewards.Add(receipt.RewardId)) return false;
            Notify(receipt.Result == AttemptPhase.Victory && receipt.Eligible ? UiSound.Reward : UiSound.Notice,
                $"RESULTADO GUARDADO · +{receipt.Coins} monedas · +{receipt.GuildFragments} fragmento de gremio");
            return true;
        }

        public void WatchConnection() => watchingConnection = true;

        private void LateUpdate()
        {
            if (voices != null)
                for (int i = 0; i < voices.Length; i++)
                    if (voices[i] != null && voices[i].isPlaying) voices[i].volume = Volume * Gain(activeCue[i]);
            Advance(Time.unscaledDeltaTime);
            if (watchingConnection && session != null && !session.Busy)
            {
                watchingConnection = false;
                Notify(session.IsRunning ? UiSound.Confirm : UiSound.Error,
                    session.IsRunning ? "SESIÓN PREPARADA" : session.Status);
            }
            ObserveHud();
        }

        public void Advance(float seconds)
        {
            if (notification == null || !notification.gameObject.activeSelf) return;
            if (noticeTween == null) return;
            noticeTween.Goto(noticeTween.Elapsed() + Mathf.Max(0, seconds), false);
            if (noticeTween.IsComplete())
            {
                notification.gameObject.SetActive(false);
                noticeTween.Kill(); noticeTween = null;
            }
        }

        private void OnDisable()
        {
            noticeTween?.Kill(); noticeTween = null;
            if (notification != null) { notification.alpha = 0; notification.gameObject.SetActive(false); }
        }

        private void ObserveHud()
        {
            if (session == null) return;
            var hunter = session.Hunter;
            if (hunter != null && hunter.Object != null && hunter.Object.IsValid)
            {
                bool cooling = hunter.AbilityCooldownSeconds > 0;
                if (observedHunter == hunter)
                {
                    if (life != hunter.Cooperation.Life) Notify(UiSound.Notice, hunter.IsStanding ? "CAZADOR EN PIE" : hunter.IsDowned ? "DERRIBADO · ESPERA AYUDA" : "ESPECTADOR");
                    else if (abilityCooling && !cooling) Notify(UiSound.Notice, "HABILIDAD DISPONIBLE · E");
                    else if (charges != hunter.HealingCharges) Play(UiSound.Notice);
                }
                observedHunter = hunter; charges = hunter.HealingCharges; life = hunter.Cooperation.Life; abilityCooling = cooling;
            }
            else observedHunter = null;
            var boss = session.Boss;
            if (boss != null && boss.Object != null && boss.Object.IsValid)
            {
                if (observedBoss == boss && phase != boss.Phase) Notify(UiSound.Notice, "FASE " + boss.Phase + " · " + boss.Definition.Boss.DisplayName);
                observedBoss = boss; phase = boss.Phase;
            }
            else observedBoss = null;
        }
    }
}
