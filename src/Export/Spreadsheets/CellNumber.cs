namespace PrinterApp.Export.Spreadsheets;

/// <summary>A number that was written in a cell, and how it was written.</summary>
/// <param name="Value">A hundredth of what is written for a percentage.</param>
internal readonly record struct CellNumber(decimal Value, NumberLook Look);

/// <param name="Decimals">How many digits follow the mark.</param>
/// <param name="IsGrouped">Whether its thousands stand apart.</param>
/// <param name="Before">The currency when it comes first, with its space. Empty otherwise.</param>
/// <param name="After">The currency when it comes last, with its space. Empty otherwise.</param>
internal readonly record struct NumberLook(int Decimals, bool IsGrouped, string Before, string After, bool IsPercentage);
