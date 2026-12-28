namespace PrinterApp.Printing.Recipes;

/// <summary>How sure it is that a recipe does what its name says on this printer.</summary>
public enum RecipeEvidence
{
    /// <summary>It should work, but nobody has seen it on this printer.</summary>
    Unverified,

    /// <summary>The printer announces it.</summary>
    Announced,

    /// <summary>The ink that was used has been measured on another printer of the same model.</summary>
    Reported,

    /// <summary>The ink that was used has been measured on this printer.</summary>
    Measured,
}
