namespace IGL.Game.Speech.Signal;

/// <summary>Why voice cannot be used. Logged, and shown to the player when the game falls back.</summary>
public enum VoiceReason
{
    None,
    ModelMissing,
    WorkerFailed,
    StartupGaveUp,
    DeviceGone,
    Deaf,
}
