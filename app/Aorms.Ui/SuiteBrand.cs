namespace Aorms.Ui;

/// <summary>The apps of the suite. Each has its own name and accent colour.</summary>
public enum SuiteApp
{
    /// <summary>AORMS-Hub: the office. Orange. Identifier remains AORMS-Hub.</summary>
    Studio,

    /// <summary>AORMS-Works: quantities and costing. Wild Sand. Identifier remains AORMS-Works.</summary>
    Metra,

    /// <summary>AORMS-Works drafting: drafting. Dark Slate Blue (Mirage). Identifier remains AORMS-Works.</summary>
    Draft,

    /// <summary>AORMS-Form: 3D and BIM form. Deep Sea Green. Planned. Identifier remains AORMS-Form.</summary>
    Form,
}

/// <summary>The names of the suite and its apps, so every app and document spells them the same way.</summary>
public static class SuiteBrand
{
    public const string Short = "AORMS";
    public const string FullName = "Open Source Architecture Suit";

    /// <summary>User-visible name of the hub. The install folder and ticket stay <c>AORMS-Hub</c>.</summary>
    public const string Hub = "AORMS-Hub";

    /// <summary>User-visible name of the quantities app. Identifiers stay <c>AORMS-Works</c>.</summary>
    public const string Quantities = "AORMS-Works";

    /// <summary>User-visible name of the drafting app. Identifiers stay <c>AORMS-Works</c>.</summary>
    public const string Drafting = "AORMS-Works drafting";

    /// <summary>User-visible name of the planned form app. Identifiers stay <c>AORMS-Form</c>.</summary>
    public const string FormName = "AORMS-Form";

    public static string Name(SuiteApp app) => app switch
    {
        SuiteApp.Studio => Hub,
        SuiteApp.Metra => Quantities,
        SuiteApp.Form => FormName,
        _ => Drafting,
    };

    /// <summary>What the app is for, in a few words.</summary>
    public static string Purpose(SuiteApp app) => app switch
    {
        SuiteApp.Studio => "Office and project management",
        SuiteApp.Metra => "Quantities, estimates and billing",
        SuiteApp.Form => "3D and BIM form",
        _ => "Drafting",
    };

    /// <summary>The name of the accent: the middle part of the SuiteAccent.* and SuiteLight.* file names.</summary>
    public static string Accent(SuiteApp app) => app switch
    {
        SuiteApp.Studio => "Orange",
        SuiteApp.Metra => "Sand",
        SuiteApp.Form => "Sea",
        _ => "Mirage",
    };
}
