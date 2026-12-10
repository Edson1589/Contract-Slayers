using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace ContractSlayers
{
    public sealed partial class UiFeedback
    {
        private readonly HashSet<PlayerRef> party = new();
        private PrivateRoomState observedRoom;
        private int observedRoomRevision = -1;
        private bool partyReady, localReady, criticalHealth, criticalStamina;
        private bool practicing, profileBlocked;
        private PracticeStep lastPracticeStep;
        private int count = -1;
        private BossController observedBoss;
        private EncounterStage observedStage;
        private int observedAttempt = -1;

        private void OnSessionInterrupted() => Play(UiSound.Error);

        private void ObserveVitals(HunterController hunter, bool continued)
        {
            bool critical = hunter.IsStanding && (session.PracticeActive || session.ArenaStage == EncounterStage.Combat);
            bool lowHealth = critical && hunter.Health <= hunter.MaxHealth * .24f;
            bool lowStamina = critical && hunter.Stamina <= hunter.MaxStamina * .09f;
            if (continued && lowHealth && !criticalHealth) Play(UiSound.LowHealth);
            else if (continued && lowStamina && !criticalStamina) Play(UiSound.LowStamina);
            criticalHealth = lowHealth;
            criticalStamina = lowStamina;
        }

        private void ObserveSessionAudio()
        {
            if (session == null || !session.IsExpedition) return;
            bool blocked = session.Progression is { CanSave: false };
            if (blocked && !profileBlocked) Play(UiSound.Error);
            profileBlocked = blocked;
            var practiceStep = session.PracticeStep;
            if (practicing && practiceStep != lastPracticeStep)
                Play(practiceStep == PracticeStep.Complete ? UiSound.Unlock : UiSound.Notice);
            practicing = session.PracticeActive;
            lastPracticeStep = practiceStep;

            var room = session.HasRoom ? session.Room : null;
            if (room != observedRoom)
            {
                observedRoom = room;
                observedRoomRevision = -1;
                party.Clear();
                partyReady = false;
                localReady = false;
            }
            if (room != null && room.Revision != observedRoomRevision)
            {
                bool joined = false, left = party.RemoveWhere(player => !room.Members.ContainsKey(player)) > 0;
                foreach (var member in room.Members)
                    if (party.Add(member.Key) && member.Key != room.Runner.LocalPlayer) joined = true;
                if (observedRoomRevision >= 0)
                {
                    if (joined) Play(UiSound.RoomJoin);
                    if (left) Play(UiSound.RoomLeave);
                    if (session.IsRefuge && (session.PartyReady && !partyReady || session.LocalHunterReady && !localReady))
                        Play(UiSound.Ready);
                }
                observedRoomRevision = room.Revision;
                partyReady = session.PartyReady;
                localReady = session.LocalHunterReady;
            }

            int remaining = session.CountingDown ? Mathf.Max(1, Mathf.CeilToInt(session.CountdownRemaining)) : -1;
            if (remaining > 0 && (count < 0 || remaining < count)) Play(UiSound.Countdown);
            count = remaining;

            var boss = session.Boss;
            if (boss == null || boss.Object == null || !boss.Object.IsValid)
            {
                observedBoss = null;
                return;
            }
            var stage = session.ArenaStage;
            if (boss == observedBoss && stage == observedStage && boss.Attempt == observedAttempt) return;
            observedBoss = boss;
            observedStage = stage;
            observedAttempt = boss.Attempt;
            if (boss.TryGetComponent<SovereignAudio>(out var sovereign) && sovereign.Ready)
            {
                if (stage == EncounterStage.Introduction)
                {
                    PlaySound(UiSound.BossTitle, sovereign.Clip(SovereignAudio.Cue.Title));
                    return;
                }
                if (stage is EncounterStage.Combat or EncounterStage.Victory) return;
            }
            Play(stage switch
            {
                EncounterStage.Introduction => UiSound.BossTitle,
                EncounterStage.Combat => UiSound.CombatStart,
                EncounterStage.Victory => UiSound.Victory,
                EncounterStage.Defeat => UiSound.Defeat,
                _ => UiSound.Count
            });
        }
    }
}
