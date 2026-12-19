using System;
using UnityEngine;

// level data and node wire definitions for cut the wires
public static class CutTheWiresLevels
{
    [Serializable]
    public struct NodeDef
    {
        public string id;
        public float x;
        public float y;
        public bool isServer;
        public bool isHacked;

        public NodeDef(string id, float x, float y, bool isServer = false, bool isHacked = false)
        {
            this.id = id;
            this.x = x;
            this.y = y;
            this.isServer = isServer;
            this.isHacked = isHacked;
        }
    }

    [Serializable]
    public struct WireDef
    {
        public string a;
        public string b;
        public float bend;
        public bool isGhost;

        public WireDef(string a, string b, float bend, bool isGhost = false)
        {
            this.a = a;
            this.b = b;
            this.bend = bend;
            this.isGhost = isGhost;
        }
    }

    [Serializable]
    public class LevelDef
    {
        public string headerLabel;
        public string archieLine;
        public int maxCuts;
        public int maxAdds;
        public NodeDef[] nodes;
        public WireDef[] solidWires;
        public WireDef[] ghostWires;
        public string[] hintCuts;
        public string[] hintAdds;
    }

    public static LevelDef[] BuildAll()
    {
        return new[]
        {
            // level 1 teach cut
            new LevelDef
            {
                headerLabel = "LV 1/5 \u2022 TEACH CUT",
                archieLine = "First one's a single hacked PC. Slice the wires touching it.",
                maxCuts = 2,
                maxAdds = 0,
                nodes = new[]
                {
                    new NodeDef("A", 0.18f, 0.34f, isServer: true),
                    new NodeDef("B", 0.48f, 0.22f),
                    new NodeDef("D", 0.48f, 0.78f),
                    new NodeDef("C", 0.80f, 0.50f, isHacked: true)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B", -0.05f),
                    new WireDef("A", "D", 0.05f),
                    new WireDef("B", "D", 0.0f),
                    new WireDef("B", "C", -0.06f),
                    new WireDef("D", "C", 0.06f)
                },
                ghostWires = Array.Empty<WireDef>(),
                hintCuts = new[] { "B-C", "D-C" },
                hintAdds = Array.Empty<string>()
            },

            // level 2 cut harder
            new LevelDef
            {
                headerLabel = "LV 2/5 \u2022 CUT (HARDER)",
                archieLine = "It's sitting in the middle of the loop now. Cut it out without breaking the outer line.",
                maxCuts = 3,
                maxAdds = 0,
                nodes = new[]
                {
                    new NodeDef("A", 0.11f, 0.50f, isServer: true),
                    new NodeDef("B", 0.34f, 0.18f),
                    new NodeDef("D", 0.66f, 0.18f),
                    new NodeDef("C", 0.50f, 0.52f, isHacked: true),
                    new NodeDef("E", 0.34f, 0.82f),
                    new NodeDef("F", 0.88f, 0.50f)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B", -0.10f),
                    new WireDef("B", "D", -0.06f),
                    new WireDef("D", "F", -0.10f),
                    new WireDef("A", "E", 0.10f),
                    new WireDef("E", "F", 0.14f),
                    new WireDef("B", "C", 0.0f),
                    new WireDef("E", "C", 0.0f),
                    new WireDef("C", "F", -0.04f)
                },
                ghostWires = Array.Empty<WireDef>(),
                hintCuts = new[] { "B-C", "E-C", "C-F" },
                hintAdds = Array.Empty<string>()
            },

            // level 3 teach add
            new LevelDef
            {
                headerLabel = "LV 3/5 \u2022 TEACH ADD (+)",
                archieLine = "Clean network — but one PC got left behind. Tap a dotted wire to reconnect it.",
                maxCuts = 0,
                maxAdds = 1,
                nodes = new[]
                {
                    new NodeDef("A", 0.14f, 0.44f, isServer: true),
                    new NodeDef("B", 0.42f, 0.22f),
                    new NodeDef("D", 0.34f, 0.78f),
                    new NodeDef("C", 0.60f, 0.78f, isHacked: true),
                    new NodeDef("E", 0.85f, 0.44f)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B", -0.06f),
                    new WireDef("A", "D", 0.06f),
                    new WireDef("B", "D", -0.04f)
                },
                ghostWires = new[]
                {
                    new WireDef("B", "E", -0.14f, isGhost: true),
                    new WireDef("D", "E", -0.08f, isGhost: true),
                    new WireDef("C", "E", 0.06f, isGhost: true)
                },
                hintCuts = Array.Empty<string>(),
                hintAdds = new[] { "B-E" }
            },

            // level 4 cut plus add
            new LevelDef
            {
                headerLabel = "LV 4/5 \u2022 CUT + ADD",
                archieLine = "Cutting that hacked PC isolates the one past it. Slice it free, then route a bypass.",
                maxCuts = 2,
                maxAdds = 1,
                nodes = new[]
                {
                    new NodeDef("A", 0.12f, 0.50f, isServer: true),
                    new NodeDef("B", 0.36f, 0.20f),
                    new NodeDef("D", 0.36f, 0.80f),
                    new NodeDef("C", 0.62f, 0.22f, isHacked: true),
                    new NodeDef("E", 0.86f, 0.52f)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B", -0.08f),
                    new WireDef("A", "D", 0.08f),
                    new WireDef("B", "C", -0.06f),
                    new WireDef("C", "E", -0.08f)
                },
                ghostWires = new[]
                {
                    new WireDef("D", "E", 0.14f, isGhost: true),
                    new WireDef("B", "D", 0.0f, isGhost: true),
                    new WireDef("A", "C", -0.02f, isGhost: true)
                },
                hintCuts = new[] { "B-C", "C-E" },
                hintAdds = new[] { "D-E" }
            },

            // level 5 finale
            new LevelDef
            {
                headerLabel = "LV 5/5 \u2022 FINALE",
                archieLine = "Two hacked PCs blocking the main line. Quarantine both and link the stranded PCs back to the server.",
                maxCuts = 4,
                maxAdds = 1,
                nodes = new[]
                {
                    new NodeDef("A", 0.10f, 0.50f, isServer: true),
                    new NodeDef("B", 0.29f, 0.22f),
                    new NodeDef("D", 0.29f, 0.78f),
                    new NodeDef("C", 0.52f, 0.22f, isHacked: true),
                    new NodeDef("F", 0.52f, 0.78f, isHacked: true),
                    new NodeDef("E", 0.75f, 0.30f),
                    new NodeDef("G", 0.89f, 0.66f)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B", -0.08f),
                    new WireDef("A", "D", 0.08f),
                    new WireDef("B", "C", 0.0f),
                    new WireDef("C", "E", 0.0f),
                    new WireDef("D", "F", 0.0f),
                    new WireDef("F", "G", 0.04f),
                    new WireDef("E", "G", -0.10f)
                },
                ghostWires = new[]
                {
                    new WireDef("B", "E", -0.22f, isGhost: true),
                    new WireDef("B", "D", 0.0f, isGhost: true),
                    new WireDef("A", "F", 0.06f, isGhost: true),
                    new WireDef("C", "G", -0.02f, isGhost: true)
                },
                hintCuts = new[] { "B-C", "C-E", "D-F", "F-G" },
                hintAdds = new[] { "B-E" }
            }
        };
    }
}
