using PrinterApp.Bridge.Contract;
using PrinterApp.Devices.Settings;
using PrinterApp.Devices.Writing;
using PrinterApp.Editing;
using PrinterApp.Export;
using PrinterApp.Imaging.Ink;
using PrinterApp.Layout;
using PrinterApp.Printing.Jobs;
using PrinterApp.Printing.Recipes;
using PrinterApp.Printing.Settings;
using PrinterApp.Raster;
using PrinterApp.Scanning;

namespace PrinterApp.App.Tests;

/// <summary>Values cross between the core and the contract by their name.</summary>
public sealed class TwinEnumTests
{
    [Fact]
    public void Each_value_of_the_core_exists_in_the_contract()
    {
        Same<PrintColor, ColorChoice>();
        Same<Sides, SidesChoice>();
        Same<PrintQuality, QualityChoice>();
        Same<InkSaving, InkSavingChoice>();
        Same<PageOrientation, OrientationChoice>();
        Same<PageScaling, ScalingChoice>();
        Same<PrintSetting, PrintSettingKind>();
        Same<JobCause, JobCauseKind>();
        Assert.Subset(Names<PrintStage>(), Names<PrintPhase>());
        Assert.Subset(Names<PrintStage>(), Names<PrintResult>());
        Assert.Subset(Names<PrintFailure>(), Names<PrintError>());
        Same<RecipeEvidence, ProofLevel>();
        Same<ScanSource, ScanSourceChoice>();
        Same<ScanColor, ScanColorChoice>();
        Same<ScanContent, ScanContentChoice>();
        Assert.Subset(Names<ScanProblem>(), Names<ScanError>());
        Same<EditKind, PageEdit>();
        Same<PdfQuality, SaveQuality>();
        Same<SettingKind, PrinterSettingKind>();
        Same<SettingClass, PrinterSettingClass>();
        Same<SettingSource, PrinterSettingSource>();
        Same<SoundLevel, KeySoundLevel>();
        Same<PrinterWriteKind, SentActionKind>();
    }

    private static void Same<TCore, TContract>() where TCore : struct, Enum where TContract : struct, Enum =>
        Assert.Equal(Names<TCore>(), Names<TContract>());

    private static HashSet<string> Names<T>() where T : struct, Enum => [.. Enum.GetNames<T>()];
}
