// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

namespace AormsWorks;

/// <summary>Product branding of AORMS-Works, part of the AORMS Suite (Human Centric Works).</summary>
public static class Branding
{
    /// <summary>Window · tile · about.</summary>
    public const string AppName = "AORMS-Works";

    /// <summary>Short mark for dense chrome.</summary>
    public const string ShortName = "AORMS-Works";

    public const string FullName = "Drafting, take-off and estimating · AORMS Suite";
    public const string SuiteLine = "AORMS Suite · Human Centric Works";
    public const string Tagline =
        "Estimation · BBS · BOQ — local quantities, estimates and billing";
    public const string HeroSupport =
        "RCC BBS, civil BOQ, shuttering, estimate & PDF drawing takeoff";

    public const string Company = "Human Centric Works";
    public const string CompanyShort = "HCW";
    public const string Location = "Hospet";
    public const string CompanyLine = "Human Centric Works · Hospet";
    public const string DevelopedBy = "Developed by Human Centric Works · Hospet";
    public const string Copyright = "© Human Centric Works · Hospet";
    public const string LicenseName = "GNU AGPL v3 (Community) or Commercial";
    public const string LicenseUrl = "https://www.gnu.org/licenses/agpl-3.0.html";
    public const string SuiteUrl = "https://github.com/HolagundiWorks/AORMS-Works";

    /// <summary>%LocalAppData% folder of AORMS-Works.</summary>
    public const string AppDataFolder = "AORMS-Works";

    public const string ProjectFileFilter = "AORMS-Works project";
    public const string ProjectExtension = Office.Shared.OdpFile.Extension;   // ".acly"

    public static string WindowTitle(string? projectName = null, bool dirty = false)
    {
        string baseTitle = string.IsNullOrWhiteSpace(projectName)
            ? AppName
            : $"{AppName} — {projectName}";
        return dirty ? $"{baseTitle} •" : baseTitle;
    }

    public static string AppDataDirectory
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            CopyEarlierSettings(root);
            var dir = Path.Combine(root, AppDataFolder);
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>
    /// The first time AORMS-Works starts, copies the settings folder of the earlier program (rate books, link rules, recent projects) into
    /// its own folder, without overwriting anything; the earlier folder is left as it is (D-3, <see cref="Office.Shared.LegacyFiles"/>).
    /// </summary>
    public static void CopyEarlierSettings(string localAppData)
    {
        var current = Path.Combine(localAppData, AppDataFolder);
        if (Directory.Exists(current)) return;
        foreach (var name in Office.Shared.LegacyFiles.SettingsFolders)
        {
            var earlier = Path.Combine(localAppData, name);
            if (!Directory.Exists(earlier)) continue;
            try { CopyFolder(earlier, current); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A half-copied folder would look like missing data: remove it so the next start tries again.
                try { if (Directory.Exists(current)) Directory.Delete(current, true); }
                catch (Exception inner) when (inner is IOException or UnauthorizedAccessException) { }
            }
            return;
        }
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), false);
        foreach (var dir in Directory.EnumerateDirectories(from))
            CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir)));
    }

    public static string ResolveAppDataFile(string fileName) => Path.Combine(AppDataDirectory, fileName);

    public static string ResolveAppDataSubdir(string subdir)
    {
        var primary = Path.Combine(AppDataDirectory, subdir);
        Directory.CreateDirectory(primary);
        return primary;
    }
}
