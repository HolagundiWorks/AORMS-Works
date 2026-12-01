namespace Aorms.Ui;

/// <summary>Shared paths under %LOCALAPPDATA% for the AORMS-Hub suite hub.</summary>
public static class SuitePaths
{
    public const string LocalFolder = "AORMS-Hub";

    public static string File(string name) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LocalFolder, name);
}
