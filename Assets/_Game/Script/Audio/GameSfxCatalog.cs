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
    [System.Serializable]
    internal sealed class Effect
    {
        [SerializeField] private AudioClip[] clips;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;
        [SerializeField, Range(0.5f, 2f)] private float pitch = 1f;

        internal float Volume => volume;
        internal float Pitch => pitch;
        internal AudioClip PickClip(GameSfxCatalog catalog) => catalog.PickClip(clips);
    }

    [Header("Random Variations")]
    [SerializeField] private Effect revolver = new();
    [SerializeField] private Effect missedShot = new();
    [SerializeField] private Effect sandFootstep = new();
    [SerializeField] private Effect woodBreak = new();
    [SerializeField] private Effect explosion = new();
    [SerializeField] private Effect dodgeCloth = new();
    [SerializeField] private Effect npcFlee = new();

    [Header("Single Clips")]
    [SerializeField] private Effect uiHover = new();
    [SerializeField] private Effect uiPointerHover = new();
    [SerializeField] private Effect uiClick = new();
    [SerializeField] private Effect dustTransition = new();
    [SerializeField] private Effect desertAmbience = new();
    [SerializeField] private Effect npcRolling = new();
    [SerializeField] private Effect interact = new();
    [SerializeField] private Effect npcGibberish = new();
    [SerializeField] private Effect npcTyping = new();
    [SerializeField] private Effect itemCollected = new();
    [SerializeField] private Effect lassoSpin = new();
    [SerializeField] private Effect lassoThrow = new();
    [SerializeField] private Effect lassoCapture = new();
    [SerializeField] private Effect pointsLost = new();
    [SerializeField] private Effect pointsGained = new();
    [SerializeField] private Effect victory = new();
    [SerializeField] private Effect defeat = new();
    [SerializeField] private Effect duelHitScream = new();
    [SerializeField] private Effect woodMove = new();
    [SerializeField] private Effect duelZoom = new();
    [SerializeField] private Effect horseReady = new();



    internal Effect GetEffect(Sfx effect) => effect switch
    {
        Sfx.Revolver => revolver,
        Sfx.MissedShot => missedShot,
        Sfx.SandFootstep => sandFootstep,
        Sfx.WoodBreak => woodBreak,
        Sfx.Explosion => explosion,
        Sfx.DodgeCloth => dodgeCloth,
        Sfx.UiHover => uiHover,
        Sfx.UiPointerHover => uiPointerHover,
        Sfx.UiClick => uiClick,
        Sfx.DustTransition => dustTransition,
        Sfx.DesertAmbience => desertAmbience,
        Sfx.NpcRolling => npcRolling,
        Sfx.NpcFlee => npcFlee,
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

    private readonly System.Random random = new();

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
