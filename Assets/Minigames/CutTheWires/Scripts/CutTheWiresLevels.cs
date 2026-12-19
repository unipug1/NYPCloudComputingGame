using System;
using UnityEngine;

// level data and routed wire definitions for cut the wires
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
        public Vector2[] elbows;
        public float badgeT;
        public bool isGhost;

        public WireDef(string a, string b, bool isGhost = false, float badgeT = 0.5f, params Vector2[] elbows)
        {
            this.a = a;
            this.b = b;
            this.isGhost = isGhost;
            this.badgeT = badgeT;
            this.elbows = elbows;
        }
    }

    [Serializable]
    public class LevelDef
    {
        public string headerLabel;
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
                headerLabel = "LV 1/5",
                maxCuts = 2,
                maxAdds = 0,
                nodes = new[]
                {
                    new NodeDef("A", 0.16f, 0.44f, isServer: true),
                    new NodeDef("B", 0.48f, 0.20f),
                    new NodeDef("D", 0.48f, 0.80f),
                    new NodeDef("C", 0.82f, 0.50f, isHacked: true)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B"),
                    new WireDef("A", "D"),
                    new WireDef("B", "D"),
                    new WireDef("B", "C"),
                    new WireDef("D", "C")
                },
                ghostWires = Array.Empty<WireDef>(),
                hintCuts = new[] { "B-C", "D-C" },
                hintAdds = Array.Empty<string>()
            },

            // level 2 cut harder
            new LevelDef
            {
                headerLabel = "LV 2/5",
                maxCuts = 3,
                maxAdds = 0,
                nodes = new[]
                {
                    new NodeDef("A", 0.10f, 0.50f, isServer: true),
                    new NodeDef("B", 0.34f, 0.18f),
                    new NodeDef("D", 0.66f, 0.18f),
                    new NodeDef("C", 0.50f, 0.50f, isHacked: true),
                    new NodeDef("E", 0.34f, 0.82f),
                    new NodeDef("F", 0.88f, 0.50f)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B"),
                    new WireDef("B", "D"),
                    new WireDef("D", "F"),
                    new WireDef("A", "E"),
                    new WireDef("E", "F", false, 0.5f, new Vector2(0.66f, 0.82f)),
                    new WireDef("B", "C"),
                    new WireDef("E", "C"),
                    new WireDef("C", "F")
                },
                ghostWires = Array.Empty<WireDef>(),
                hintCuts = new[] { "B-C", "E-C", "C-F" },
                hintAdds = Array.Empty<string>()
            },

            // level 3 teach add
            new LevelDef
            {
                headerLabel = "LV 3/5",
                maxCuts = 0,
                maxAdds = 1,
                nodes = new[]
                {
                    new NodeDef("A", 0.12f, 0.44f, isServer: true),
                    new NodeDef("B", 0.40f, 0.20f),
                    new NodeDef("D", 0.32f, 0.80f),
                    new NodeDef("C", 0.58f, 0.80f, isHacked: true),
                    new NodeDef("E", 0.86f, 0.46f)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B"),
                    new WireDef("A", "D"),
                    new WireDef("B", "D")
                },
                ghostWires = new[]
                {
                    new WireDef("B", "E", true, 0.46f, new Vector2(0.64f, 0.20f)),
                    new WireDef("D", "E", true, 0.52f, new Vector2(0.58f, 0.48f)),
                    new WireDef("C", "E", true, 0.46f, new Vector2(0.76f, 0.80f))
                },
                hintCuts = Array.Empty<string>(),
                hintAdds = new[] { "B-E" }
            },

            // level 4 cut plus add with clean non overlapping routes
            new LevelDef
            {
                headerLabel = "LV 4/5",
                maxCuts = 2,
                maxAdds = 1,
                nodes = new[]
                {
                    new NodeDef("A", 0.10f, 0.50f, isServer: true),
                    new NodeDef("B", 0.36f, 0.18f),
                    new NodeDef("D", 0.36f, 0.82f),
                    new NodeDef("C", 0.64f, 0.20f, isHacked: true),
                    new NodeDef("E", 0.88f, 0.50f)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B"),
                    new WireDef("A", "D"),
                    new WireDef("B", "C"),
                    new WireDef("C", "E")
                },
                ghostWires = new[]
                {
                    new WireDef("D", "E", true, 0.52f, new Vector2(0.66f, 0.82f)),
                    new WireDef("B", "D", true, 0.64f),
                    new WireDef("A", "C", true, 0.68f, new Vector2(0.48f, 0.42f))
                },
                hintCuts = new[] { "B-C", "C-E" },
                hintAdds = new[] { "D-E" }
            },

            // level 5 finale with generous spacing between routes
            new LevelDef
            {
                headerLabel = "LV 5/5",
                maxCuts = 4,
                maxAdds = 1,
                nodes = new[]
                {
                    new NodeDef("A", 0.08f, 0.50f, isServer: true),
                    new NodeDef("B", 0.28f, 0.24f),
                    new NodeDef("D", 0.28f, 0.80f),
                    new NodeDef("C", 0.52f, 0.24f, isHacked: true),
                    new NodeDef("F", 0.52f, 0.80f, isHacked: true),
                    new NodeDef("E", 0.76f, 0.28f),
                    new NodeDef("G", 0.91f, 0.72f)
                },
                solidWires = new[]
                {
                    new WireDef("A", "B"),
                    new WireDef("A", "D"),
                    new WireDef("B", "C"),
                    new WireDef("C", "E"),
                    new WireDef("D", "F"),
                    new WireDef("F", "G"),
                    new WireDef("E", "G")
                },
                ghostWires = new[]
                {
                    new WireDef("B", "E", true, 0.50f, new Vector2(0.38f, 0.04f), new Vector2(0.66f, 0.04f)),
                    new WireDef("B", "D", true, 0.36f),
                    new WireDef("A", "F", true, 0.68f, new Vector2(0.28f, 0.58f)),
                    new WireDef("C", "G", true, 0.52f, new Vector2(0.66f, 0.56f))
                },
                hintCuts = new[] { "B-C", "C-E", "D-F", "F-G" },
                hintAdds = new[] { "B-E" }
            }
        };
    }
}
