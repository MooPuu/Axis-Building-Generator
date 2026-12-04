using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AxisBuildingGenerator.Core
{
    public enum FootprintShape
    {
        Rectangle,
        LShape,
        UShape,
        TShape,
        Courtyard,
        CrossShape,
        HShape,
        Trapezoid,
        Hexagon,
        Octagon,
        ChamferedCorner,
        Polygon
    }

    public enum ArchitecturalStyle
    {
        ModernCommercial,
        EuropeanHistoric,
        KowloonUrban,
        IndustrialBrick,
        JapaneseMinka,
        NordicTimber,
        ArtDeco1930s,
        CyberpunkNeoTokyo,
        ParisianHaussmann,
        BrutalistConcrete,
        FuturisticDiagrid,
        VictorianTownhouse
    }

    public enum MeshQualityLevel
    {
        GameReady,
        LowPoly,
        MediumPoly,
        HighPoly
    }

    public enum TextureQualityLevel
    {
        Low_512,
        Medium_1K,
        High_2K,
        Ultra_4K
    }

    public enum PbrTexturePreset
    {
        StyleDefault,
        RedBrick,
        ConcreteTiles,
        ArchitecturalPanels,
        LimestonePlaster,
        WoodPlanks,
        CeramicRoof,
        CustomUploaded
    }

    public enum BuildingCondition
    {
        Normal,
        Abandoned,
        PostApocalyptic
    }

    public enum RoofType
    {
        FlatParapet,
        PitchedGable,
        PitchedHip,
        MansardZinc,
        ArtDecoSpire,
        RooftopGarden,
        HelipadSkylight
    }

    public enum WindowStyle
    {
        StyleAuto,
        GeorgianSash,
        ModernRibbon,
        RomanesqueArched,
        IndustrialLoft,
        FrenchJuliet,
        DeepRevealBrutalist,
        LouveredShutters
    }

    public enum BalconyStyle
    {
        StyleAuto,
        ModernGlass,
        WroughtIron,
        CarvedStone,
        IndustrialSteel,
        NordicTimber
    }

    public enum EntranceStyle
    {
        StyleAuto,
        ClassicalPortico,
        ModernRevolvingGlass,
        CommercialStorefront,
        IndustrialRollUpDock,
        RecessedPorchSteps
    }

    public enum SafetyLadderType
    {
        None,
        ClassicFireEscape,
        VerticalCagedLadder,
        IndustrialExteriorStairs
    }

    public enum LadderPlacement
    {
        RearFacade,
        LeftSide,
        RightSide
    }

    public class BuildingParameters
    {
        // Footprint & Dimensions
        public FootprintShape Shape { get; set; } = FootprintShape.Rectangle;
        public float Width { get; set; } = 24.0f; // meters (X axis)
        public float Depth { get; set; } = 18.0f; // meters (Z axis)
        public float CutoutWidth { get; set; } = 8.0f;
        public float CutoutDepth { get; set; } = 8.0f;
        public List<Vector2> CustomFootprint { get; set; } = new List<Vector2>();

        // Height & Floors
        public int TotalFloors { get; set; } = 8;
        public float GroundFloorHeight { get; set; } = 4.5f;
        public float UpperFloorHeight { get; set; } = 3.5f;
        public float BayWidth { get; set; } = 3.0f;

        // Setbacks & Massing
        public bool EnableSetback { get; set; } = true;
        public int SetbackStartFloor { get; set; } = 6;
        public float SetbackDepth { get; set; } = 3.0f;

        // Window & Balcony Architectural Styles
        public WindowStyle WindowType { get; set; } = WindowStyle.StyleAuto;
        public bool EnableBalconies { get; set; } = true;
        public float BalconyFrequency { get; set; } = 0.4f;
        public BalconyStyle BalconyType { get; set; } = BalconyStyle.StyleAuto;

        // Ground Floor Entrances
        public EntranceStyle EntranceType { get; set; } = EntranceStyle.StyleAuto;

        // Safety Ladders & Fire Escapes
        public SafetyLadderType SafetyLadder { get; set; } = SafetyLadderType.ClassicFireEscape;
        public LadderPlacement SafetyLadderPosition { get; set; } = LadderPlacement.RearFacade;

        // Facade Props & Attachments (Dishes, AC, Billboards, Downspouts)
        public bool EnableFacadeProps { get; set; } = true;
        public float FacadePropsDensity { get; set; } = 0.5f;
        public bool EnableDownspouts { get; set; } = true;
        public bool EnableSecondaryEntrances { get; set; } = true;
        public bool EnableGroundArcade { get; set; } = false;

        // Streetscape & Urban Context
        public bool EnableSidewalk { get; set; } = true;
        public float SidewalkWidth { get; set; } = 3.2f;

        // Architectural Style & Randomization
        public ArchitecturalStyle Style { get; set; } = ArchitecturalStyle.ModernCommercial;
        public int RandomSeed { get; set; } = 1337;

        // Building Condition & Decay Simulation
        public BuildingCondition Condition { get; set; } = BuildingCondition.Normal;
        public float DecayIntensity { get; set; } = 0.6f;
        public bool EnableBoardedWindows { get; set; } = true;
        public bool EnableOvergrownIvy { get; set; } = true;
        public bool EnableStructuralDamage { get; set; } = true;

        // Quality & Optimization
        public MeshQualityLevel PolyLevel { get; set; } = MeshQualityLevel.MediumPoly;
        public TextureQualityLevel TextureQuality { get; set; } = TextureQualityLevel.Medium_1K;
        public PbrTexturePreset TexturePreset { get; set; } = PbrTexturePreset.StyleDefault;

        // Roof System
        public RoofType Roof { get; set; } = RoofType.FlatParapet;
        public float ParapetHeight { get; set; } = 1.1f;
        public float RoofOverhang { get; set; } = 0.4f;
        public float RooftopDetailDensity { get; set; } = 0.6f;

        // Environmental Weather Simulation
        public float SnowAccumulation { get; set; } = 0.0f;
        public float RainWetness { get; set; } = 0.0f;
        public float EdgeWear { get; set; } = 0.2f;

        // Lighting & Interiors
        public float NightWindowEmission { get; set; } = 0.65f;
        public bool InteriorParallaxEnabled { get; set; } = true;

        // Texture & Color Overrides
        public float TextureTilingScale { get; set; } = 1.0f;
        public string WallTintHex { get; set; } = "#FFFFFF";
        public string GlassTintHex { get; set; } = "#FFFFFF";
        public string TrimTintHex { get; set; } = "#FFFFFF";

        // Custom Uploaded PBR Texture
        public string? CustomDiffuseBase64 { get; set; }
        public string? CustomNormalBase64 { get; set; }
        public string? CustomRoughnessBase64 { get; set; }
        public string? CustomTextureName { get; set; }

        public BuildingParameters Clone()
        {
            var copy = (BuildingParameters)MemberwiseClone();
            if (CustomFootprint != null)
                copy.CustomFootprint = new List<Vector2>(CustomFootprint);
            return copy;
        }

        private static readonly JsonSerializerOptions _presetJsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            IncludeFields = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public string ToPresetJson() => JsonSerializer.Serialize(this, _presetJsonOptions);

        public static BuildingParameters? FromPresetJson(string json)
            => JsonSerializer.Deserialize<BuildingParameters>(json, _presetJsonOptions);
    }
}
