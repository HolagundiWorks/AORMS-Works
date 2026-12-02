namespace Aorms.Ui;

/// <summary>Shared paths under %LOCALAPPDATA% for the AORMS Suite.</summary>
public static class SuitePaths
{
    public const string LocalFolder = "AORMS";

    public static string File(string name) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LocalFolder, name);
}
