namespace Office.Shared;

/// <summary>Suite launch and shared local state (AORMS-Hub hub). Used by AORMS-Works, AORMS-Hub, and AORMS-Works drafting.</summary>
public static class SuiteWire
{
    public const string LocalAppFolder = "AORMS-Hub";

    public const string EnvCompany = "AORMS_COMPANY";
    public const string EnvTicket = "AORMS_TICKET";
    public const string EnvUser = "AORMS_USER";
    public const string EnvOfficeDll = "AORMS_OFFICE_DLL";
    public const string EnvProjectId = "AORMS_PROJECT_ID";
    public const string EnvProjectAcly = "AORMS_PROJECT_ACLY";
    public const string EnvProjectName = "AORMS_PROJECT_NAME";

    public const string EnvAiRole = "AORMS_AI_ROLE";
    public const string EnvAiHost = "AORMS_AI_HOST";
    public const string EnvAiPort = "AORMS_AI_PORT";
    public const string EnvAiToken = "AORMS_AI_TOKEN";

    public const string EnvUpdateChannel = "AORMS_UPDATE_CHANNEL_URL";

    public const string ProjectFileFormat = "acly";
    public const string ActiveProjectFormat = "studio-active-project";
    public const string SelectedProjectFormat = "studio-selected-project";
    public const string SelectedProjectFile = "selected-project.json";

    /// <summary>
    /// A suite environment variable (<c>AORMS_…</c>), or the earlier name (<see cref="LegacyFiles.EnvPrefix"/>) when it is unset or empty.
    /// Null when neither is set.
    /// </summary>
    public static string? Env(string name)
    {
        if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } v) return v;
        return name.StartsWith("AORMS_", StringComparison.Ordinal) &&
               Environment.GetEnvironmentVariable(LegacyFiles.EnvPrefix + name["AORMS_".Length..]) is { Length: > 0 } old ? old : null;
    }

    /// <summary><c>AORMS_LOCAL_DIR</c> moves the whole local state folder (tests and hand runs on a scratch folder); otherwise <c>%LOCALAPPDATA%\AORMS-Hub</c>.</summary>
    public static string LocalDirectory =>
        Env("AORMS_LOCAL_DIR") is { } d
            ? d
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LocalAppFolder);

    public static string LocalPath(string fileName) =>
        Path.Combine(LocalDirectory, fileName);

    public static bool IsProjectFormat(string? format) =>
        format is ProjectFileFormat || (format is not null && Array.IndexOf(LegacyFiles.ProjectFormats, format) >= 0);

    public static bool IsActiveProjectFormat(string? format) =>
        format is ActiveProjectFormat or LegacyFiles.ActiveProjectFormat;
}
