using Unity.Cinemachine;
using UnityEngine;
using Stage = WorldFlow.TutorialStage;

public sealed class TutorialSequence : MonoBehaviour
{
    private enum Phase { Walking, Waiting, WelcomeTravel, Welcome, Opening, BootsPreview, BootsTutorial, Exploring, Briefing, BriefingPreview }

    [SerializeField] private PlayerMovement player;
    [SerializeField] private PlayerInteraction playerInteraction;
    [SerializeField] private CinemachineCamera tutorialCamera;
    [SerializeField] private Transform hurtWalkPoint;
    [SerializeField] private NpcDialogue npc;
    [SerializeField] private NpcFleeMovement guide;
    [SerializeField] private Transform[] guidePoints;
    [SerializeField] private MissionInteraction[] missions;
    [SerializeField] private DialogueManager dialogue;
    [SerializeField] private ItemInspection inspection;
    [SerializeField] private DialogueStep[] opening;
    [SerializeField] private DialogueLine bootsTutorial;
    [SerializeField] private DialogueStep[] briefings;
    [SerializeField] private DialogueLine[] fleeLines = System.Array.Empty<DialogueLine>();
    [SerializeField] private DialogueLine cityFarewell;

    private Phase phase;
    private float wait;
    private DialogueLine pendingFleeLine;
    private bool warnedThisEscape;

    internal bool CanTalk => guide.IsAtGuidePoint &&
        (phase == Phase.Welcome || (phase == Phase.Exploring && (NeedsBriefing || NeedsCityFarewell)));

    private bool NeedsBriefing => WorldFlow.TutorialProgress is Stage.LassoTalk or Stage.DuelTalk or Stage.FpsTalk;
    private bool NeedsCityFarewell => WorldFlow.TutorialProgress == Stage.CityReady &&
        !WorldFlow.HasHeardTutorialFarewell;
    private int CurrentGuidePoint => ((int)WorldFlow.TutorialProgress + 1) / 2;

    private void Awake()
    {
        npc.SetTutorial(this);
        guide.SetGuideFleeAllowed(false);
    }

    private void Start()
    {
        guide.FleeStarted += OnGuideFled;
        RefreshMissions();
        if (WorldFlow.TutorialProgress == Stage.Intro)
        {
            tutorialCamera.Follow = null;
            player.SetTutorialHurt(true);
            playerInteraction.enabled = false;
            player.WalkForTutorial(hurtWalkPoint);
            phase = Phase.Walking;
            return;
        }

        int? returnPoint = WorldFlow.ConsumeTutorialReturnPoint();
        int current = CurrentGuidePoint;
        if (!returnPoint.HasValue)
            RestorePlayerPosition();

        guide.PlaceGuideAt(guidePoints[returnPoint is > 0 ? returnPoint.Value : current]);
        EnterExploration();
    }

    private void OnDestroy()
    {
        if (guide != null)
            guide.FleeStarted -= OnGuideFled;
    }

    private void Update()
    {
        if (GameMenuController.BlocksGameplay || WorldFlow.IsLoading)
            return;

        switch (phase)
        {
            case Phase.Walking when !player.IsTutorialWalking:
                wait = 0.5f;
                phase = Phase.Waiting;
                break;
            case Phase.Waiting:
                wait -= Time.deltaTime;
                if (wait <= 0f)
                {
                    guide.SetGuidePoint(guidePoints[0], player);
                    phase = Phase.WelcomeTravel;
                }
                break;
            case Phase.WelcomeTravel when guide.IsAtGuidePoint:
                phase = Phase.Welcome;
                playerInteraction.enabled = true;
                break;
            case Phase.BootsPreview when !inspection.IsShowing:
                player.SetTutorialHurt(false);
                player.SetTutorialMovementBlocked(false);
                tutorialCamera.Follow = player.transform;
                WorldFlow.AdvanceTutorial(Stage.Intro, Stage.LassoTalk);
                dialogue.TryPlayTutorial(bootsTutorial);
                phase = Phase.BootsTutorial;
                break;
            case Phase.BootsTutorial when !dialogue.IsPlaying:
                EnterExploration();
                break;
            case Phase.Exploring:
                UpdateFleeWarning();
                break;
            case Phase.BriefingPreview when !inspection.IsShowing:
                FinishBriefing();
                break;
        }
    }

    internal void Talk(PlayerMovement target)
    {
        if (target != player || !CanTalk)
            return;

        if (phase == Phase.Welcome)
        {
            var steps = (DialogueStep[])opening.Clone();
            steps[^1] = steps[^1].WithCompletionListener(() => phase = Phase.BootsPreview);
            if (dialogue.TryPlay(steps, player, npc))
                phase = Phase.Opening;
            return;
        }

        DialogueStep step;
        if (NeedsCityFarewell)
        {
            step = new DialogueStep(cityFarewell, DialogueModeOverride.Normal);
            step.AddCompletionListener(FinishCityFarewell);
        }
        else
        {
            step = briefings[CurrentGuidePoint - 1]
                .WithCompletionListener(() => phase = Phase.BriefingPreview);
        }

        if (dialogue.TryPlay(new[] { step }, player, npc))
        {
            guide.SetGuideFleeAllowed(false);
            phase = Phase.Briefing;
        }
    }

    private void FinishCityFarewell()
    {
        WorldFlow.RecordTutorialFarewell();
        guide.SetGuideFleeAllowed(true);
        phase = Phase.Exploring;
    }

    private void FinishBriefing()
    {
        Stage briefing = WorldFlow.TutorialProgress;
        WorldFlow.AdvanceTutorial(briefing, (Stage)((int)briefing + 1));
        RefreshMissions();
        guide.SetGuideFleeAllowed(true);
        phase = Phase.Exploring;
    }

    private void EnterExploration()
    {
        player.SetTutorialHurt(false);
        player.SetTutorialMovementBlocked(false);
        tutorialCamera.Follow = player.transform;
        guide.SetGuidePoint(guidePoints[CurrentGuidePoint], player);
        guide.SetGuideFleeAllowed(true);
        phase = Phase.Exploring;
    }

    private void RestorePlayerPosition()
    {
        int completed = ((int)WorldFlow.TutorialProgress - 1) / 2;
        int entranceIndex = WorldFlow.TutorialProgress == Stage.CityReady
            ? missions.Length - 1
            : (NeedsBriefing ? completed - 1 : CurrentGuidePoint - 1);

        if (entranceIndex >= 0 && missions[entranceIndex].TryGetReturnPoint(player, out Transform point))
            player.Teleport(point);
        else
            player.Teleport(new Vector3(hurtWalkPoint.position.x, player.transform.position.y, hurtWalkPoint.position.z),
                hurtWalkPoint.rotation);
    }

    private void RefreshMissions()
    {
        foreach (MissionInteraction mission in missions)
            mission.RefreshTutorialOutline();
    }

    private void OnGuideFled()
    {
        if (warnedThisEscape || pendingFleeLine != null)
            return;

        warnedThisEscape = true;
        DialogueLine[] available = System.Array.FindAll(fleeLines,
            line => line != null && line.Mode == DialogueMode.ActiveTutorial);
        if (available.Length > 0)
            pendingFleeLine = available[Random.Range(0, available.Length)];
    }

    private void UpdateFleeWarning()
    {
        if (pendingFleeLine != null && !dialogue.IsPlaying && !inspection.IsShowing &&
            dialogue.TryPlayTutorial(pendingFleeLine))
            pendingFleeLine = null;

        if (guide.IsAtGuidePoint)
            warnedThisEscape = false;
    }
}
