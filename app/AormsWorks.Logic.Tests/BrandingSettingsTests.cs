// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using AormsWorks;
using Xunit;

namespace AormsWorks.Logic.Tests;

public sealed class BrandingSettingsTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), "aorms-works-settings-" + Guid.NewGuid().ToString("N"));

    public BrandingSettingsTests() => Directory.CreateDirectory(_root);
    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void The_earlier_settings_folder_is_copied_once_and_left_in_place()
    {
        var earlier = Path.Combine(_root, Office.Shared.LegacyFiles.SettingsFolders[0]);
        Directory.CreateDirectory(Path.Combine(earlier, "rate-books"));
        File.WriteAllText(Path.Combine(earlier, "rate-books", "dsr.json"), "{}");

        Branding.CopyEarlierSettings(_root);

        var current = Path.Combine(_root, Branding.AppDataFolder);
        Assert.True(File.Exists(Path.Combine(current, "rate-books", "dsr.json")));
        Assert.True(Directory.Exists(earlier), "the earlier folder stays for an earlier version");

        File.WriteAllText(Path.Combine(current, "rate-books", "dsr.json"), "{\"changed\":true}");
        Branding.CopyEarlierSettings(_root);
        Assert.Equal("{\"changed\":true}", File.ReadAllText(Path.Combine(current, "rate-books", "dsr.json")));
    }

    [Fact]
    public void Nothing_happens_without_an_earlier_folder()
    {
        Branding.CopyEarlierSettings(_root);
        Assert.False(Directory.Exists(Path.Combine(_root, Branding.AppDataFolder)));
    }
}
