using System;
using System.Collections.Generic;
using System.Numerics;

namespace AxisBuildingGenerator.Core
{
    public class StylePalette
    {
        public string Name { get; set; } = "";
        public Vector3 WallColor { get; set; }
        public Vector3 WallTrimColor { get; set; }
        public Vector3 WindowFrameColor { get; set; }
        public Vector3 GlassColor { get; set; }
        public Vector3 RoofColor { get; set; }
        public Vector3 PlinthColor { get; set; }
        public Vector3 MetalColor { get; set; }

        public float WallRoughness { get; set; } = 0.8f;
        public float GlassRoughness { get; set; } = 0.05f;
        public float MetalRoughness { get; set; } = 0.3f;
        public float Metalness { get; set; } = 0.8f;
        public float DefaultBayWidth { get; set; } = 3.0f;
        public string PreferredTextureKey { get; set; } = "concrete";
        public WindowStyle DefaultWindowStyle { get; set; } = WindowStyle.ModernRibbon;
        public BalconyStyle DefaultBalconyStyle { get; set; } = BalconyStyle.ModernGlass;
        public EntranceStyle DefaultEntranceStyle { get; set; } = EntranceStyle.ModernRevolvingGlass;
    }

    public static class StyleRegistry
    {
        public static StylePalette Get(ArchitecturalStyle style)
        {
            switch (style)
            {
                case ArchitecturalStyle.ModernCommercial:
                    return new StylePalette
                    {
                        Name = "Modern Commercial",
                        WallColor = new Vector3(0.42f, 0.45f, 0.48f),
                        WallTrimColor = new Vector3(0.22f, 0.24f, 0.27f),
                        WindowFrameColor = new Vector3(0.18f, 0.19f, 0.21f),
                        GlassColor = new Vector3(0.25f, 0.48f, 0.60f),
                        RoofColor = new Vector3(0.35f, 0.37f, 0.40f),
                        PlinthColor = new Vector3(0.28f, 0.30f, 0.33f),
                        MetalColor = new Vector3(0.75f, 0.77f, 0.80f),
                        WallRoughness = 0.4f,
                        GlassRoughness = 0.02f,
                        DefaultBayWidth = 3.2f,
                        PreferredTextureKey = "tiles",
                        DefaultWindowStyle = WindowStyle.ModernRibbon,
                        DefaultBalconyStyle = BalconyStyle.ModernGlass,
                        DefaultEntranceStyle = EntranceStyle.ModernRevolvingGlass
                    };

                case ArchitecturalStyle.EuropeanHistoric:
                    return new StylePalette
                    {
                        Name = "European Historic",
                        WallColor = new Vector3(0.90f, 0.86f, 0.78f),
                        WallTrimColor = new Vector3(0.96f, 0.93f, 0.86f),
                        WindowFrameColor = new Vector3(0.95f, 0.94f, 0.90f),
                        GlassColor = new Vector3(0.25f, 0.38f, 0.48f),
                        RoofColor = new Vector3(0.38f, 0.42f, 0.48f),
                        PlinthColor = new Vector3(0.68f, 0.64f, 0.58f),
                        MetalColor = new Vector3(0.20f, 0.20f, 0.22f),
                        WallRoughness = 0.8f,
                        GlassRoughness = 0.08f,
                        DefaultBayWidth = 2.8f,
                        PreferredTextureKey = "plaster",
                        DefaultWindowStyle = WindowStyle.RomanesqueArched,
                        DefaultBalconyStyle = BalconyStyle.CarvedStone,
                        DefaultEntranceStyle = EntranceStyle.ClassicalPortico
                    };

                case ArchitecturalStyle.KowloonUrban:
                    return new StylePalette
                    {
                        Name = "Kowloon Urban",
                        WallColor = new Vector3(0.65f, 0.63f, 0.58f),
                        WallTrimColor = new Vector3(0.48f, 0.46f, 0.42f),
                        WindowFrameColor = new Vector3(0.35f, 0.36f, 0.38f),
                        GlassColor = new Vector3(0.28f, 0.35f, 0.30f),
                        RoofColor = new Vector3(0.45f, 0.43f, 0.40f),
                        PlinthColor = new Vector3(0.42f, 0.40f, 0.36f),
                        MetalColor = new Vector3(0.70f, 0.52f, 0.38f),
                        WallRoughness = 0.9f,
                        GlassRoughness = 0.2f,
                        DefaultBayWidth = 2.4f,
                        PreferredTextureKey = "concrete",
                        DefaultWindowStyle = WindowStyle.IndustrialLoft,
                        DefaultBalconyStyle = BalconyStyle.IndustrialSteel,
                        DefaultEntranceStyle = EntranceStyle.CommercialStorefront
                    };

                case ArchitecturalStyle.IndustrialBrick:
                    return new StylePalette
                    {
                        Name = "Industrial Brick",
                        WallColor = new Vector3(0.72f, 0.34f, 0.22f),
                        WallTrimColor = new Vector3(0.82f, 0.80f, 0.75f),
                        WindowFrameColor = new Vector3(0.16f, 0.18f, 0.16f),
                        GlassColor = new Vector3(0.22f, 0.30f, 0.36f),
                        RoofColor = new Vector3(0.30f, 0.31f, 0.33f),
                        PlinthColor = new Vector3(0.52f, 0.50f, 0.48f),
                        MetalColor = new Vector3(0.45f, 0.48f, 0.52f),
                        WallRoughness = 0.85f,
                        GlassRoughness = 0.08f,
                        DefaultBayWidth = 3.0f,
                        PreferredTextureKey = "brick",
                        DefaultWindowStyle = WindowStyle.IndustrialLoft,
                        DefaultBalconyStyle = BalconyStyle.IndustrialSteel,
                        DefaultEntranceStyle = EntranceStyle.IndustrialRollUpDock
                    };

                case ArchitecturalStyle.JapaneseMinka:
                    return new StylePalette
                    {
                        Name = "Japanese Minka",
                        WallColor = new Vector3(0.92f, 0.90f, 0.84f),
                        WallTrimColor = new Vector3(0.32f, 0.20f, 0.14f),
                        WindowFrameColor = new Vector3(0.38f, 0.26f, 0.18f),
                        GlassColor = new Vector3(0.85f, 0.82f, 0.76f),
                        RoofColor = new Vector3(0.26f, 0.28f, 0.30f),
                        PlinthColor = new Vector3(0.50f, 0.48f, 0.44f),
                        MetalColor = new Vector3(0.55f, 0.45f, 0.35f),
                        WallRoughness = 0.7f,
                        GlassRoughness = 0.3f,
                        DefaultBayWidth = 2.6f,
                        PreferredTextureKey = "wood",
                        DefaultWindowStyle = WindowStyle.LouveredShutters,
                        DefaultBalconyStyle = BalconyStyle.NordicTimber,
                        DefaultEntranceStyle = EntranceStyle.RecessedPorchSteps
                    };

                case ArchitecturalStyle.NordicTimber:
                    return new StylePalette
                    {
                        Name = "Nordic Timber",
                        WallColor = new Vector3(0.68f, 0.18f, 0.15f),
                        WallTrimColor = new Vector3(0.96f, 0.96f, 0.94f),
                        WindowFrameColor = new Vector3(0.96f, 0.96f, 0.94f),
                        GlassColor = new Vector3(0.22f, 0.32f, 0.42f),
                        RoofColor = new Vector3(0.24f, 0.24f, 0.28f),
                        PlinthColor = new Vector3(0.52f, 0.52f, 0.50f),
                        MetalColor = new Vector3(0.85f, 0.85f, 0.90f),
                        WallRoughness = 0.75f,
                        GlassRoughness = 0.05f,
                        DefaultBayWidth = 3.0f,
                        PreferredTextureKey = "wood",
                        DefaultWindowStyle = WindowStyle.GeorgianSash,
                        DefaultBalconyStyle = BalconyStyle.NordicTimber,
                        DefaultEntranceStyle = EntranceStyle.RecessedPorchSteps
                    };

                case ArchitecturalStyle.ArtDeco1930s:
                    return new StylePalette
                    {
                        Name = "Art Deco / Manhattan 1930s",
                        WallColor = new Vector3(0.36f, 0.38f, 0.40f), // Charcoal limestone
                        WallTrimColor = new Vector3(0.85f, 0.72f, 0.35f), // Golden bronze accents
                        WindowFrameColor = new Vector3(0.20f, 0.18f, 0.15f),
                        GlassColor = new Vector3(0.18f, 0.26f, 0.32f),
                        RoofColor = new Vector3(0.30f, 0.32f, 0.35f),
                        PlinthColor = new Vector3(0.22f, 0.24f, 0.26f), // Polished black granite
                        MetalColor = new Vector3(0.90f, 0.78f, 0.42f), // Rich gold leaf / bronze
                        WallRoughness = 0.5f,
                        GlassRoughness = 0.03f,
                        DefaultBayWidth = 3.0f,
                        PreferredTextureKey = "tiles",
                        DefaultWindowStyle = WindowStyle.DeepRevealBrutalist,
                        DefaultBalconyStyle = BalconyStyle.WroughtIron,
                        DefaultEntranceStyle = EntranceStyle.ClassicalPortico
                    };

                case ArchitecturalStyle.CyberpunkNeoTokyo:
                    return new StylePalette
                    {
                        Name = "Cyberpunk Neo-Tokyo",
                        WallColor = new Vector3(0.15f, 0.16f, 0.18f), // Matte black carbon composite
                        WallTrimColor = new Vector3(0.00f, 0.85f, 1.00f), // Cyan neon luminescent trim
                        WindowFrameColor = new Vector3(0.10f, 0.11f, 0.12f),
                        GlassColor = new Vector3(0.08f, 0.15f, 0.22f), // Tinted stealth glass
                        RoofColor = new Vector3(0.12f, 0.13f, 0.15f),
                        PlinthColor = new Vector3(0.08f, 0.09f, 0.10f),
                        MetalColor = new Vector3(1.00f, 0.10f, 0.55f), // Magenta holographic trim
                        WallRoughness = 0.3f,
                        GlassRoughness = 0.01f,
                        DefaultBayWidth = 2.8f,
                        PreferredTextureKey = "tiles",
                        DefaultWindowStyle = WindowStyle.ModernRibbon,
                        DefaultBalconyStyle = BalconyStyle.IndustrialSteel,
                        DefaultEntranceStyle = EntranceStyle.CommercialStorefront
                    };

                case ArchitecturalStyle.ParisianHaussmann:
                    return new StylePalette
                    {
                        Name = "Parisian Haussmann",
                        WallColor = new Vector3(0.92f, 0.88f, 0.82f), // Creamy Lutetian limestone
                        WallTrimColor = new Vector3(0.97f, 0.94f, 0.88f), // Carved stone corbels
                        WindowFrameColor = new Vector3(0.96f, 0.95f, 0.92f),
                        GlassColor = new Vector3(0.22f, 0.32f, 0.42f),
                        RoofColor = new Vector3(0.32f, 0.36f, 0.42f), // Blue-grey zinc mansard
                        PlinthColor = new Vector3(0.70f, 0.66f, 0.60f),
                        MetalColor = new Vector3(0.12f, 0.12f, 0.14f), // Black wrought-iron filigree
                        WallRoughness = 0.75f,
                        GlassRoughness = 0.05f,
                        DefaultBayWidth = 3.0f,
                        PreferredTextureKey = "plaster",
                        DefaultWindowStyle = WindowStyle.FrenchJuliet,
                        DefaultBalconyStyle = BalconyStyle.WroughtIron,
                        DefaultEntranceStyle = EntranceStyle.ClassicalPortico
                    };

                case ArchitecturalStyle.BrutalistConcrete:
                    return new StylePalette
                    {
                        Name = "Brutalist Concrete",
                        WallColor = new Vector3(0.60f, 0.59f, 0.57f), // Board-formed raw concrete
                        WallTrimColor = new Vector3(0.48f, 0.47f, 0.45f), // Recessed shadow reveals
                        WindowFrameColor = new Vector3(0.20f, 0.20f, 0.20f),
                        GlassColor = new Vector3(0.18f, 0.22f, 0.24f), // Heavy solar tinted glass
                        RoofColor = new Vector3(0.50f, 0.49f, 0.48f),
                        PlinthColor = new Vector3(0.40f, 0.39f, 0.38f),
                        MetalColor = new Vector3(0.40f, 0.42f, 0.45f),
                        WallRoughness = 0.95f,
                        GlassRoughness = 0.1f,
                        DefaultBayWidth = 3.4f,
                        PreferredTextureKey = "concrete",
                        DefaultWindowStyle = WindowStyle.DeepRevealBrutalist,
                        DefaultBalconyStyle = BalconyStyle.CarvedStone,
                        DefaultEntranceStyle = EntranceStyle.RecessedPorchSteps
                    };

                case ArchitecturalStyle.FuturisticDiagrid:
                    return new StylePalette
                    {
                        Name = "Futuristic Diagrid",
                        WallColor = new Vector3(0.20f, 0.40f, 0.55f), // Reflective curtain wall blue glass
                        WallTrimColor = new Vector3(0.95f, 0.96f, 0.98f), // Bright white diagrid exoskeleton
                        WindowFrameColor = new Vector3(0.90f, 0.92f, 0.95f),
                        GlassColor = new Vector3(0.15f, 0.55f, 0.70f),
                        RoofColor = new Vector3(0.85f, 0.88f, 0.92f),
                        PlinthColor = new Vector3(0.25f, 0.28f, 0.32f),
                        MetalColor = new Vector3(0.95f, 0.96f, 0.98f),
                        WallRoughness = 0.15f,
                        GlassRoughness = 0.01f,
                        DefaultBayWidth = 3.5f,
                        PreferredTextureKey = "tiles",
                        DefaultWindowStyle = WindowStyle.ModernRibbon,
                        DefaultBalconyStyle = BalconyStyle.ModernGlass,
                        DefaultEntranceStyle = EntranceStyle.ModernRevolvingGlass
                    };

                case ArchitecturalStyle.VictorianTownhouse:
                    return new StylePalette
                    {
                        Name = "Victorian Townhouse",
                        WallColor = new Vector3(0.68f, 0.28f, 0.20f), // Rich Victorian red brick
                        WallTrimColor = new Vector3(0.95f, 0.93f, 0.88f), // Cream stone portico
                        WindowFrameColor = new Vector3(0.95f, 0.93f, 0.88f),
                        GlassColor = new Vector3(0.24f, 0.32f, 0.40f),
                        RoofColor = new Vector3(0.26f, 0.27f, 0.30f), // Welsh slate
                        PlinthColor = new Vector3(0.55f, 0.52f, 0.48f),
                        MetalColor = new Vector3(0.15f, 0.15f, 0.18f),
                        WallRoughness = 0.85f,
                        GlassRoughness = 0.06f,
                        DefaultBayWidth = 2.8f,
                        PreferredTextureKey = "brick",
                        DefaultWindowStyle = WindowStyle.GeorgianSash,
                        DefaultBalconyStyle = BalconyStyle.WroughtIron,
                        DefaultEntranceStyle = EntranceStyle.RecessedPorchSteps
                    };

                default:
                    return Get(ArchitecturalStyle.ModernCommercial);
            }
        }
    }
}
