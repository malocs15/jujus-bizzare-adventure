// Each skill's value is the player level that unlocks it (section 4.1 of the plan).
public enum Skill
{
    Rush = 1,
    Grab = 2,
    Parry = 3,
    AssistedJump = 4,
    ChargedPunch = 5
}

public static class PlayerProgression
{
    public static int Level =>
        GameManager.Instance != null ? GameManager.Instance.PlayerLevel : GameManager.MaxLevel;

    public static bool IsUnlocked(Skill skill)
    {
        return Level >= (int)skill;
    }
}