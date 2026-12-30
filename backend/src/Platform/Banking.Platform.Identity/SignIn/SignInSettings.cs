using Banking.BuildingBlocks.Application.Settings;

namespace Banking.Platform.Identity.SignIn;

/// <summary>Sign-in switches and limits the administrator controls.</summary>
public sealed class SignInSettings : ISettingDefinitionProvider
{
    public const string Category = "Sign-in";
    public const string SelfSignupEnabled = "signin.selfSignup.enabled";
    public const string MaxFailedAttempts = "signin.maxFailedAttempts";
    public const string LockoutMinutes = "signin.lockoutMinutes";
    public const string SessionHours = "signin.sessionHours";

    public IEnumerable<SettingDefinition> GetDefinitions() =>
    [
        SettingDefinition.Boolean(SelfSignupEnabled, Category, "Customer sign-up", "Let new customers create their own sign-in online. Existing users can still sign in when this is off.", true, 1),
        SettingDefinition.Integer(MaxFailedAttempts, Category, "Failed attempts before lock", "Wrong passwords in a row before the sign-in is locked.", 5, 3, 20, "attempts", 2),
        SettingDefinition.Integer(LockoutMinutes, Category, "Lock duration", "How long a locked sign-in stays locked.", 15, 1, 1440, "minutes", 3),
        SettingDefinition.Integer(SessionHours, Category, "Session length", "How long a sign-in lasts before the user must sign in again.", 8, 1, 24, "hours", 4),
    ];
}
