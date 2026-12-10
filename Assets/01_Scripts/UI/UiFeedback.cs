using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace ContractSlayers
{
    public enum UiSound
    {
        Hover, Click, Confirm, Cancel, Open, Close, Contract, Purchase, Reward, Error, Locked, Damage, Stamina, Notice,
        Setting, BoardOpen, BoardClose, ForgeOpen, ForgeClose, ForgeSelect, ContractSeal, ContractReceived, Unlock, Reset,
        RoomJoin, RoomLeave, Ready, Countdown, BossTitle, CombatStart, Victory, Defeat, Result, LowHealth, LowStamina, Count
    }

    [DisallowMultipleComponent]
    public sealed partial class UiFeedback : MonoBehaviour
    {
        [SerializeField] private TrialSession session;
        [SerializeField] private AudioClip[] clips;
        [SerializeField] private SoundVariations[] variants;
        [SerializeField] private ExpeditionScore score;
        [SerializeField] private AudioSource[] voices;
        [SerializeField] private CanvasGroup notification;
        [SerializeField] private TMP_Text notificationText;
        [SerializeField] private UnityEngine.UI.Image notificationAccent;
        [SerializeField] private UiBurstGraphic notificationBurst;
        private readonly float[] nextSound = new float[(int)UiSound.Count];
        private readonly HashSet<string> rewards = new HashSet<string>();
        private readonly UiSound[] activeCue = new UiSound[3];
        private readonly int[] lastTake = new int[(int)UiSound.Count];
        private readonly System.Random variation = new();
        private Sequence noticeTween;
        private HunterController observedHunter;
        private int charges;
        private HunterLifeState life;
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

        private void Awake()
        {
            System.Array.Fill(lastTake, -1);
            if (session != null) session.SessionInterrupted += OnSessionInterrupted;
        }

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
            nextSound[index] = time + (cue switch
            {
                UiSound.Hover => .07f,
                UiSound.Damage or UiSound.Stamina => .6f,
                UiSound.LowHealth or UiSound.LowStamina => 4f,
                UiSound.Setting => .22f,
                _ => .15f
            });
            return true;
        }

        public void Play(UiSound cue) => PlaySound(cue, null);

        private void PlaySound(UiSound cue, AudioClip overrideClip)
        {
            if (!Application.isPlaying || !AcceptSound(cue, Time.unscaledTime)) return;
            int index = (int)cue;
            if (clips == null || index >= clips.Length || overrideClip == null && clips[index] == null ||
                voices == null || voices.Length != activeCue.Length || Volume <= 0) return;
            int priority = Priority(cue);
            int channel = cue == UiSound.Hover ? 0 : priority == 0 ? 1 : 2;
            var voice = voices[channel];
            if (voice == null || channel == 2 && voice.isPlaying && Priority(activeCue[channel]) > priority) return;
            voice.Stop();
            activeCue[channel] = cue;
            var takes = variants != null && index < variants.Length ? variants[index] : null;
            voice.clip = overrideClip != null ? overrideClip : takes?.Pick(variation, ref lastTake[index]) ?? clips[index];
            voice.pitch = Mathf.Lerp(.978f, 1.025f, (float)variation.NextDouble());
            voice.priority = channel == 2 ? 144 : channel == 1 ? 182 : 215;
            voice.volume = Volume * Gain(cue);
            voice.Play();
        }

        private static float Gain(UiSound cue) => cue switch
        {
            UiSound.Hover or UiSound.Stamina or UiSound.Damage => .16f,
            UiSound.Setting or UiSound.Countdown => .25f,
            UiSound.Reward or UiSound.Purchase or UiSound.Unlock or UiSound.Victory => .50f,
            UiSound.LowHealth or UiSound.LowStamina => .35f,
            _ => .36f
        };

        private static int Priority(UiSound cue) => cue switch
        {
            UiSound.Error or UiSound.Victory or UiSound.Defeat => 4,
            UiSound.Reward or UiSound.Purchase or UiSound.Unlock or UiSound.BossTitle or UiSound.CombatStart or UiSound.Locked => 3,
            UiSound.Ready or UiSound.Countdown or UiSound.ContractReceived => 2,
            UiSound.Notice or UiSound.Damage or UiSound.Stamina or UiSound.RoomJoin or UiSound.RoomLeave or
                UiSound.LowHealth or UiSound.LowStamina or UiSound.Result => 1,
            _ => 0
        };

        public void Notify(UiSound cue, string message) => ShowNotification(cue, message, null);

        private void ShowNotification(UiSound cue, string message, AudioClip overrideClip)
        {
            PlaySound(cue, overrideClip);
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
            bool victory = receipt.Result == AttemptPhase.Victory && receipt.Eligible;
            bool milestone = victory && (receipt.GrantedSupremeGuild || !string.IsNullOrEmpty(receipt.GrantedSeal) ||
                receipt.GrantedPm > 0 || !string.IsNullOrEmpty(receipt.GrantedAchievements));
            AudioClip accent = null;
            var boss = session?.Boss;
            if (victory && receipt.BossId == CampaignRules.BossIds[4] && boss != null && boss.TryGetComponent<SovereignAudio>(out var sovereign))
                accent = sovereign.Clip(receipt.GrantedSupremeGuild ? SovereignAudio.Cue.Campaign : SovereignAudio.Cue.Seal);
            ShowNotification(milestone ? UiSound.Unlock : victory ? UiSound.Reward : UiSound.Notice,
                $"RESULTADO GUARDADO · +{receipt.Coins} monedas · +{receipt.GuildFragments} fragmento de gremio", accent);
            if (milestone && accent == null && Application.isPlaying) score?.PlayMilestone();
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
                Notify(session.IsRunning ? UiSound.RoomJoin : UiSound.Error,
                    session.IsRunning ? "SESIÓN PREPARADA" : session.Status);
            }
            ObserveHud();
            ObserveSessionAudio();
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
            if (voices != null)
                foreach (var voice in voices)
                    if (voice != null) voice.Stop();
        }

        private void ObserveHud()
        {
            if (session == null) return;
            var hunter = session.Hunter;
            if (hunter != null && hunter.Object != null && hunter.Object.IsValid)
            {
                if (observedHunter == hunter)
                {
                    if (life != hunter.Cooperation.Life) Notify(UiSound.Notice, hunter.IsStanding ? "CAZADOR EN PIE" : hunter.IsDowned ? "DERRIBADO · ESPERA AYUDA" : "ESPECTADOR");
                    else if (charges < hunter.HealingCharges) Play(UiSound.Notice);
                }
                ObserveVitals(hunter, observedHunter == hunter);
                observedHunter = hunter; charges = hunter.HealingCharges; life = hunter.Cooperation.Life;
            }
            else observedHunter = null;
        }

        private void OnDestroy()
        {
            if (session != null) session.SessionInterrupted -= OnSessionInterrupted;
        }
    }
}
