namespace Aorms.Ui;

/// <summary>The apps of the AORMS Suite that use this library.</summary>
public enum SuiteApp
{
    /// <summary>AORMS-Hub: the office.</summary>
    Hub,

    /// <summary>AORMS-Works: drafting, take-off, estimating and billing.</summary>
    Works,

    /// <summary>AORMS-Form: 3D and BIM form.</summary>
    Form,
}

/// <summary>The names of the suite and its apps, so every app and document spells them the same way.</summary>
public static class SuiteBrand
{
    public const string Short = "AORMS";
    public const string FullName = "AORMS Suite";

    public const string Hub = "AORMS-Hub";
    public const string Works = "AORMS-Works";
    public const string Mobile = "AORMS-Mobile";
    public const string FormName = "AORMS-Form";

    public static string Name(SuiteApp app) => app switch
    {
        SuiteApp.Hub => Hub,
        SuiteApp.Form => FormName,
        _ => Works,
    };

    /// <summary>What the app is for, in a few words.</summary>
    public static string Purpose(SuiteApp app) => app switch
    {
        SuiteApp.Hub => "Office and project management",
        SuiteApp.Form => "3D and BIM form",
        _ => "Drafting, take-off and estimating",
    };

    /// <summary>The name of the accent: the middle part of the SuiteAccent.* and SuiteLight.* file names. The AORMS-UI tokens replace these.</summary>
    public static string Accent(SuiteApp app) => app switch
    {
        SuiteApp.Hub => "Orange",
        SuiteApp.Form => "Sea",
        _ => "Sand",
    };
}
