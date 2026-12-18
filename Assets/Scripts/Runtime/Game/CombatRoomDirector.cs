using System.Collections.Generic;
using LastDelivery.AI;
using LastDelivery.Combat;
using LastDelivery.Core;
using LastDelivery.NPC;
using LastDelivery.Player;
using LastDelivery.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace LastDelivery.Game
{
    public enum RoomPhase
    {
        /// <summary>Enzo hasn't been recognised yet.</summary>
        Waiting,
        Fighting,
        Won,
        Lost,
    }

    /// <summary>
    /// Runs the diner test fight, which mirrors mission beat 5: two men in the back booth recognise
    /// Enzo when he comes in, two more arrive by car a few seconds later. Tracks the result and
    /// restarts on Enter so the room can be replayed quickly.
    /// </summary>
    public sealed class CombatRoomDirector : MonoBehaviour
    {
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] EnzoController enzo;
        [Tooltip("The men in the back booth.")]
        [SerializeField] EnemyBrain[] firstWave = new EnemyBrain[0];
        [Tooltip("The men in the car: inactive until it pulls up.")]
        [SerializeField] EnemyBrain[] secondWave = new EnemyBrain[0];
        [Tooltip("Entering this box (the diner's floor) gets Enzo recognised.")]
        [SerializeField] Bounds recognitionZone = new Bounds(Vector3.zero, new Vector3(16f, 4f, 11f));
        [SerializeField] Transform car;
        [SerializeField] Vector3 carArrivePosition;
        [SerializeField] float carDriveSeconds = 2.6f;
        [Tooltip("Seconds into the fight before the car arrives (sooner if one of the first two goes down).")]
        [SerializeField] float reinforcementDelay = 8f;
        [SerializeField] Intimidatable owner;
        [SerializeField] string recognitionSpeaker = "Gunman";
        [SerializeField] string recognitionLine = "Hey... that's him. That's the guy!";

        public RoomPhase Phase { get; private set; } = RoomPhase.Waiting;
        public bool ReinforcementsSent { get; private set; }
        public bool ReinforcementsArrived { get; private set; }
        public float FightSeconds => Phase == RoomPhase.Waiting ? 0f : (endTime > 0f ? endTime : Time.time) - fightStart;
        public float DamageTaken { get; private set; }
        public int Headshots { get; private set; }
        public bool OwnerPaid { get; private set; }
        public int EnemiesLeft
        {
            get
            {
                int left = 0;
                foreach (var e in AllEnemies())
                    if (e != null && !e.IsDead)
                        left++;
                return left;
            }
        }
        public string Objective => Phase switch
        {
            RoomPhase.Waiting => "Go into the diner.",
            RoomPhase.Fighting => ReinforcementsSent && !ReinforcementsArrived ? "A car is pulling up outside!" : $"Take them down ({EnemiesLeft} left).",
            RoomPhase.Won => "Room clear.",
            _ => "Enzo is down.",
        };

        float fightStart;
        float endTime;
        Vector3 carStartPosition;
        float carTimer;
        InputAction submit;
        PlayerCombat combat;

        void Awake()
        {
            if (car != null)
                carStartPosition = car.position;
            if (inputActions != null)
                submit = inputActions.FindAction("UI/Submit", false);
            foreach (var e in secondWave)
                if (e != null)
                    e.gameObject.SetActive(false);
        }

        void OnEnable() => submit?.Enable();

        void Start()
        {
            if (enzo != null)
            {
                combat = enzo.GetComponent<PlayerCombat>();
                if (enzo.Damageable != null)
                    enzo.Damageable.Damaged += info => DamageTaken += info.amount;
                if (combat != null)
                    combat.ShotLanded += shot =>
                    {
                        if (shot.killed && shot.zone == HitZone.Head)
                            Headshots++;
                    };
            }
            if (owner != null)
                owner.Complied += () => OwnerPaid = true;
        }

        IEnumerable<EnemyBrain> AllEnemies()
        {
            foreach (var e in firstWave)
                yield return e;
            foreach (var e in secondWave)
                yield return e;
        }

        void Update()
        {
            switch (Phase)
            {
                case RoomPhase.Waiting:
                    if (enzo == null)
                        break;
                    bool inside = recognitionZone.Contains(enzo.transform.position);
                    bool noticed = false;
                    foreach (var e in firstWave)
                        noticed |= e != null && e.IsAware;
                    bool shooting = combat != null && combat.ShotsFired > 0;
                    if (inside || noticed || shooting)
                        StartFight();
                    break;

                case RoomPhase.Fighting:
                    UpdateReinforcements();
                    if (enzo != null && enzo.State == EnzoState.Dead)
                        End(RoomPhase.Lost);
                    else if (ReinforcementsArrived && EnemiesLeft == 0)
                        End(RoomPhase.Won);
                    break;

                case RoomPhase.Won:
                case RoomPhase.Lost:
                    if (submit != null && submit.WasPressedThisFrame() || Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
                        SceneBoot.Restart();
                    break;
            }
        }

        public void StartFight()
        {
            if (Phase != RoomPhase.Waiting)
                return;
            Phase = RoomPhase.Fighting;
            fightStart = Time.time;
            Subtitles.Show(recognitionSpeaker, recognitionLine, 2.5f);
            Vector3 threat = enzo != null ? enzo.transform.position : transform.position;
            foreach (var e in firstWave)
                if (e != null)
                    e.ForceAlert(threat);
        }

        /// <summary>Starts the whole fight at once for an automated performance run.</summary>
        public void BeginForPerfRun()
        {
            StartFight();
            SendReinforcements();
        }

        void UpdateReinforcements()
        {
            if (!ReinforcementsSent)
            {
                bool firstDown = false;
                foreach (var e in firstWave)
                    firstDown |= e != null && e.IsDead;
                if (Time.time - fightStart >= reinforcementDelay || firstDown)
                    SendReinforcements();
                return;
            }
            if (ReinforcementsArrived)
                return;
            carTimer += Time.deltaTime;
            float t = Mathf.Clamp01(carTimer / Mathf.Max(0.1f, carDriveSeconds));
            if (car != null)
                car.position = Vector3.Lerp(carStartPosition, carArrivePosition, 1f - (1f - t) * (1f - t)); // ease out: braking
            if (t >= 1f)
                Arrive();
        }

        public void SendReinforcements()
        {
            if (ReinforcementsSent)
                return;
            ReinforcementsSent = true;
            carTimer = 0f;
            if (car == null)
                Arrive();
        }

        void Arrive()
        {
            ReinforcementsArrived = true;
            if (car != null && car.TryGetComponent(out NavMeshObstacle obstacle))
                obstacle.enabled = true; // so the men walk around the car, not through it
            foreach (var e in secondWave)
                if (e != null)
                    e.gameObject.SetActive(true);
        }

        void End(RoomPhase result)
        {
            Phase = result;
            endTime = Time.time;
            AttackTokens.Reset();
        }

        public void Configure(InputActionAsset input, EnzoController player, EnemyBrain[] wave1, EnemyBrain[] wave2,
            Bounds zone, Transform carRoot, Vector3 carArrive, Intimidatable diningOwner)
        {
            inputActions = input;
            enzo = player;
            firstWave = wave1;
            secondWave = wave2;
            recognitionZone = zone;
            car = carRoot;
            carArrivePosition = carArrive;
            owner = diningOwner;
        }
    }
}
