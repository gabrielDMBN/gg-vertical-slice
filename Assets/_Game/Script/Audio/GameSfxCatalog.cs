using UnityEngine;

internal enum Sfx
{
    Revolver,
    MissedShot,
    SandFootstep,
    WoodBreak,
    Explosion,
    DodgeCloth,
    UiHover,
    UiPointerHover,
    UiClick,
    DustTransition,
    DesertAmbience,
    NpcRolling,
    NpcFlee,
    Interact,
    NpcGibberish,
    NpcTyping,
    ItemCollected,
    LassoSpin,
    LassoThrow,
    LassoCapture,
    PointsLost,
    PointsGained,
    Victory,
    Defeat,
    DuelHitScream,
    WoodMove,
    DuelZoom,
    HorseReady
}

public sealed class GameSfxCatalog : ScriptableObject
{
    [Header("Random Variations")]
    [SerializeField] private AudioClip[] revolver;
    [SerializeField] private AudioClip[] missedShot;
    [SerializeField] private AudioClip[] sandFootstep;
    [SerializeField] private AudioClip[] woodBreak;
    [SerializeField] private AudioClip[] explosion;
    [SerializeField] private AudioClip[] dodgeCloth;
    [SerializeField] private AudioClip[] npcFlee;

    [Header("Single Clips")]
    [SerializeField] private AudioClip uiHover;
    [SerializeField] private AudioClip uiPointerHover;
    [SerializeField] private AudioClip uiClick;
    [SerializeField] private AudioClip dustTransition;
    [SerializeField] private AudioClip desertAmbience;
    [SerializeField] private AudioClip npcRolling;
    [SerializeField] private AudioClip interact;
    [SerializeField] private AudioClip npcGibberish;
    [SerializeField] private AudioClip npcTyping;
    [SerializeField] private AudioClip itemCollected;
    [SerializeField] private AudioClip lassoSpin;
    [SerializeField] private AudioClip lassoThrow;
    [SerializeField] private AudioClip lassoCapture;
    [SerializeField] private AudioClip pointsLost;
    [SerializeField] private AudioClip pointsGained;
    [SerializeField] private AudioClip victory;
    [SerializeField] private AudioClip defeat;
    [SerializeField] private AudioClip duelHitScream;
    [SerializeField] private AudioClip woodMove;
    [SerializeField] private AudioClip duelZoom;
    [SerializeField] private AudioClip horseReady;

    private readonly System.Random random = new();

    internal AudioClip GetClip(Sfx effect) => effect switch
    {
        Sfx.Revolver => PickClip(revolver),
        Sfx.MissedShot => PickClip(missedShot),
        Sfx.SandFootstep => PickClip(sandFootstep),
        Sfx.WoodBreak => PickClip(woodBreak),
        Sfx.Explosion => PickClip(explosion),
        Sfx.DodgeCloth => PickClip(dodgeCloth),
        Sfx.UiHover => uiHover,
        Sfx.UiPointerHover => uiPointerHover,
        Sfx.UiClick => uiClick,
        Sfx.DustTransition => dustTransition,
        Sfx.DesertAmbience => desertAmbience,
        Sfx.NpcRolling => npcRolling,
        Sfx.NpcFlee => PickClip(npcFlee),
        Sfx.Interact => interact,
        Sfx.NpcGibberish => npcGibberish,
        Sfx.NpcTyping => npcTyping,
        Sfx.ItemCollected => itemCollected,
        Sfx.LassoSpin => lassoSpin,
        Sfx.LassoThrow => lassoThrow,
        Sfx.LassoCapture => lassoCapture,
        Sfx.PointsLost => pointsLost,
        Sfx.PointsGained => pointsGained,
        Sfx.Victory => victory,
        Sfx.Defeat => defeat,
        Sfx.DuelHitScream => duelHitScream,
        Sfx.WoodMove => woodMove,
        Sfx.DuelZoom => duelZoom,
        Sfx.HorseReady => horseReady,
        _ => null
    };

    private AudioClip PickClip(AudioClip[] clips)
    {
        if (clips == null)
            return null;

        AudioClip selected = null;
        int validCount = 0;
        foreach (AudioClip clip in clips)
        {
            if (clip != null && random.Next(++validCount) == 0)
                selected = clip;
        }
        return selected;
    }
}
