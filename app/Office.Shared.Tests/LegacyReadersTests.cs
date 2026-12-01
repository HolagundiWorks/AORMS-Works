// SPDX-License-Identifier: AGPL-3.0-or-later
// SPDX-FileCopyrightText: 2026 Human Centric Works, Hospet

using Office.Shared;
using Office.Shared.SmartBlocks;
using Xunit;

namespace Office.Shared.Tests;

/// <summary>Values written before the rename are still read (owner answer D-3); new values are written.</summary>
public sealed class LegacyReadersTests
{
    [Fact]
    public void A_suite_variable_falls_back_to_the_earlier_name_and_the_new_name_wins()
    {
        const string name = "AORMS_LEGACY_PROBE";
        var earlier = LegacyFiles.EnvPrefix + "LEGACY_PROBE";
        try
        {
            Environment.SetEnvironmentVariable(name, null);
            Environment.SetEnvironmentVariable(earlier, null);
            Assert.Null(SuiteWire.Env(name));
            Environment.SetEnvironmentVariable(earlier, "old");
            Assert.Equal("old", SuiteWire.Env(name));
            Environment.SetEnvironmentVariable(name, "new");
            Assert.Equal("new", SuiteWire.Env(name));
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
            Environment.SetEnvironmentVariable(earlier, null);
        }
    }

    [Fact]
    public void New_project_files_write_acly_and_earlier_format_values_are_read()
    {
        Assert.Equal("acly", SuiteWire.ProjectFileFormat);
        Assert.True(SuiteWire.IsProjectFormat("acly"));
        Assert.All(LegacyFiles.ProjectFormats, f => Assert.True(SuiteWire.IsProjectFormat(f)));
        Assert.False(SuiteWire.IsProjectFormat("something-else"));
        Assert.False(SuiteWire.IsProjectFormat(null));
    }

    [Fact]
    public void A_smart_block_library_with_the_earlier_format_is_read()
    {
        Assert.Empty(SmartBlockDef.ReadLibrary("{\"format\":\"" + LegacyFiles.SmartBlocksFormat + "\",\"version\":1,\"blocks\":[]}"));
        Assert.Empty(SmartBlockDef.ReadLibrary("{\"format\":\"aorms-smartblocks\",\"version\":1,\"blocks\":[]}"));
        Assert.Throws<SmartBlockException>(() => SmartBlockDef.ReadLibrary("{\"format\":\"other\",\"version\":1,\"blocks\":[]}"));
    }
}
