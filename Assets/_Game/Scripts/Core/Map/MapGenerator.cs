using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Generates a Slay-the-Spire inspired procedural node map.
///
/// Layout (10 floors, indices 0–9):
///   Floor 0          – always Normal encounters (first floor)
///   Floors 1–6       – random mix of Normal, Elite, Rest, Shop, Secret
///   Floor 7          – always Secret (eighth floor)
///   Floor 8          – always Rest  (right before the boss)
///   Floor 9          – single Boss node (all floor-8 nodes connect into it)
///
/// Connections are generated so that edges never cross (no visual crossover).
/// </summary>

namespace Game.Core.Map
{
    public class MapGenerator : MonoBehaviour
    {
        [Header("Map Dimensions")]
        [Tooltip("Total number of floors including the boss floor.")]
        [SerializeField] private int totalLayers = 10;

        [Tooltip("Minimum nodes per floor (boss floor always has 1).")]
        [SerializeField] private int minNodesPerLayer = 2;

        [Tooltip("Maximum nodes per floor (boss floor always has 1).")]
        [SerializeField] private int maxNodesPerLayer = 4;

        [Header("Path Settings")]
        [Tooltip("Number of independent paths to guarantee from floor 0 to the boss.")]
        [SerializeField] private int pathCount = 3;

        [Header("Random Seed (0 = random)")]
        [SerializeField] private int seed = 0;
        public int Seed { get => seed; set => seed = value; }

        [Header("Player current floor")]
        [SerializeField] private int currentFloor = 0;
        public int CurrentFloor => currentFloor;

        private GameplayMap map;

        /// <summary>
        /// Reference to the most recently generated map.
        /// </summary>
        public GameplayMap Map => map;

        // ─────────────────────────────────────────────
        //  Public API
        // ─────────────────────────────────────────────

        [ContextMenu("Generate and Log Map to Console")]
        public void DebugMap()
        {
            map.PrintDebug();
        }

        /// <summary>
        /// Generate a new map and return it.
        /// </summary>

        public GameplayMap GenerateMap()
        {
            if (seed == 0)
            {
                seed = UnityEngine.Random.Range(10000, 999999);
            }
            System.Random rng = new System.Random(seed);

            map = new GameplayMap { totalLayers = totalLayers };

            // 1. Create nodes per layer
            CreateNodes(rng);

            // 2. Lay down guaranteed non-crossing paths
            CreatePaths(rng);

            // 3. Add extra non-crossing connections for variety
            AddExtraConnections(rng);

            // 4. Assign room types according to the rules
            AssignRoomTypes(rng);

            // 5. Compute x-positions for visual layout
            ComputeXPositions();

            return map;
        }

        // ─────────────────────────────────────────────
        //  Step 1 – Create nodes
        // ─────────────────────────────────────────────

        private void CreateNodes(System.Random rng)
        {
            map.layers.Clear();
            map.nodes.Clear();

            for (int layer = 0; layer < totalLayers; layer++)
            {
                var layerNodes = new List<RoomNode>();

                // Boss floor always has exactly one node
                int nodeCount;
                if (layer == totalLayers - 1)
                {
                    nodeCount = 1;
                }
                else
                {
                    nodeCount = rng.Next(minNodesPerLayer, maxNodesPerLayer + 1);
                    // Make sure the first layer has at least pathCount nodes so
                    // every path can start on a unique column
                    if (layer == 0)
                        nodeCount = Mathf.Max(nodeCount, pathCount);
                }

                for (int col = 0; col < nodeCount; col++)
                {
                    var node = new RoomNode
                    {
                        id = $"node_{layer}_{col}",
                        layer = layer,
                        column = col
                    };
                    layerNodes.Add(node);
                    map.nodes[node.id] = node;
                }

                map.layers.Add(layerNodes);
            }
        }

        // ─────────────────────────────────────────────
        //  Step 2 – Guaranteed paths (no crossover)
        // ─────────────────────────────────────────────

        /// <summary>
        /// Lays down <see cref="pathCount"/> independent paths from layer 0 to
        /// the boss on the last layer.  Each path picks a column in the current
        /// layer and connects it to the same-or-adjacent column in the next layer,
        /// keeping paths sorted so they never cross.
        /// </summary>
        private void CreatePaths(System.Random rng)
        {
            // Start each path on a unique column in layer 0
            int firstLayerSize = map.layers[0].Count;
            var startColumns = new List<int>();
            for (int i = 0; i < firstLayerSize; i++) startColumns.Add(i);
            Shuffle(startColumns, rng);

            int[] pathColumns = new int[pathCount];
            for (int p = 0; p < pathCount; p++)
                pathColumns[p] = startColumns[p % startColumns.Count];

            // Sort so path 0 starts on the leftmost column, etc.
            System.Array.Sort(pathColumns);

            for (int layer = 0; layer < totalLayers - 1; layer++)
            {
                int nextLayerSize = map.layers[layer + 1].Count;

                // Determine target columns in the next layer for each path
                int[] nextColumns = new int[pathCount];

                for (int p = 0; p < pathCount; p++)
                {
                    // Boss layer → all converge on column 0
                    if (layer + 1 == totalLayers - 1)
                    {
                        nextColumns[p] = 0;
                    }
                    else
                    {
                        // Pick a reachable column: same, left, or right (clamped)
                        int target = pathColumns[p] + rng.Next(-1, 2);
                        target = Mathf.Clamp(target, 0, nextLayerSize - 1);
                        nextColumns[p] = target;
                    }
                }

                // Enforce non-crossing: path i must have nextColumn <= path i+1
                EnforceNonCrossingOrder(nextColumns, nextLayerSize);

                // Create edges
                for (int p = 0; p < pathCount; p++)
                {
                    var fromNode = map.layers[layer][pathColumns[p]];
                    var toNode = map.layers[layer + 1][nextColumns[p]];
                    AddEdge(fromNode, toNode);
                }

                // Advance
                for (int p = 0; p < pathCount; p++)
                    pathColumns[p] = nextColumns[p];
            }
        }

        /// <summary>
        /// Adjusts the target columns so that no two paths cross.
        /// After this call, nextColumns[0] <= nextColumns[1] <= ... (sorted order).
        /// Values are clamped within [0, maxCol].
        /// </summary>
        private void EnforceNonCrossingOrder(int[] nextColumns, int maxCount)
        {
            // Sort keeps paths from crossing
            System.Array.Sort(nextColumns);

            // Clamp into valid range
            for (int i = 0; i < nextColumns.Length; i++)
                nextColumns[i] = Mathf.Clamp(nextColumns[i], 0, maxCount - 1);
        }

        // ─────────────────────────────────────────────
        //  Step 3 – Extra non-crossing connections
        // ─────────────────────────────────────────────

        /// <summary>
        /// Iterates every node and tries adding an edge to an adjacent-column node
        /// in the next layer, as long as it wouldn't cause a visual crossover.
        /// Also ensures every node has at least one outgoing edge.
        /// </summary>
        private void AddExtraConnections(System.Random rng)
        {
            for (int layer = 0; layer < totalLayers - 1; layer++)
            {
                var currentLayer = map.layers[layer];
                var nextLayer = map.layers[layer + 1];

                for (int col = 0; col < currentLayer.Count; col++)
                {
                    var node = currentLayer[col];

                    // Ensure every node (except boss-floor) has at least one out-edge
                    if (node.outNodeIds.Count == 0)
                    {
                        // Connect to the nearest column in the next layer
                        int targetCol = Mathf.Clamp(col, 0, nextLayer.Count - 1);
                        AddEdge(node, nextLayer[targetCol]);
                    }

                    // Try adding edges to same / adjacent columns if no crossover
                    int minTarget = Mathf.Max(0, col - 1);
                    int maxTarget = Mathf.Min(nextLayer.Count - 1, col + 1);

                    for (int t = minTarget; t <= maxTarget; t++)
                    {
                        // Skip if already connected
                        if (node.outNodeIds.Contains(nextLayer[t].id)) continue;

                        // Only add with some probability to keep the map interesting
                        if (rng.NextDouble() > 0.3) continue;

                        // Check crossover: an edge (col → t) crosses an existing
                        // edge (col2 → t2) when col < col2 and t > t2 (or vice-versa).
                        if (!WouldCauseCrossover(layer, col, t))
                        {
                            AddEdge(node, nextLayer[t]);
                        }
                    }
                }
            }

            // Final pass: ensure every node in layers 1..N-2 has at least one
            // incoming edge (otherwise it's unreachable).
            for (int layer = 1; layer < totalLayers; layer++)
            {
                var currentLayer = map.layers[layer];
                var prevLayer = map.layers[layer - 1];

                for (int col = 0; col < currentLayer.Count; col++)
                {
                    var node = currentLayer[col];
                    bool hasIncoming = false;

                    foreach (var prevNode in prevLayer)
                    {
                        if (prevNode.outNodeIds.Contains(node.id))
                        {
                            hasIncoming = true;
                            break;
                        }
                    }

                    if (!hasIncoming)
                    {
                        // Connect from nearest column in previous layer
                        int srcCol = Mathf.Clamp(col, 0, prevLayer.Count - 1);

                        // Walk outward if that would cause a crossover
                        if (!WouldCauseCrossover(layer - 1, srcCol, col))
                        {
                            AddEdge(prevLayer[srcCol], node);
                        }
                        else
                        {
                            // Fallback: try all previous-layer nodes
                            for (int s = 0; s < prevLayer.Count; s++)
                            {
                                if (!WouldCauseCrossover(layer - 1, s, col))
                                {
                                    AddEdge(prevLayer[s], node);
                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Returns true if adding the edge (fromCol → toCol) on this layer would
        /// cross any already existing edge.
        /// </summary>
        private bool WouldCauseCrossover(int layerIndex, int fromCol, int toCol)
        {
            var currentLayer = map.layers[layerIndex];
            var nextLayer = map.layers[layerIndex + 1];

            for (int c = 0; c < currentLayer.Count; c++)
            {
                if (c == fromCol) continue;

                var otherNode = currentLayer[c];
                foreach (var outId in otherNode.outNodeIds)
                {
                    var target = map.GetNode(outId);
                    if (target == null || target.layer != layerIndex + 1) continue;

                    int otherToCol = target.column;

                    // Two edges cross when one goes left-to-right and the other
                    // goes right-to-left relative to each other.
                    if ((fromCol < c && toCol > otherToCol) ||
                        (fromCol > c && toCol < otherToCol))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // ─────────────────────────────────────────────
        //  Step 4 – Assign room types
        // ─────────────────────────────────────────────

        /// <summary>
        /// Assigns room types respecting the game rules:
        ///   - Floor 0: Normal
        ///   - Floor totalLayers-3 (floor 7): Secret
        ///   - Floor totalLayers-2 (floor 8): Rest
        ///   - Floor totalLayers-1 (floor 9): Boss
        ///   - Everything else: weighted random (Normal, Elite, Rest, Shop, Secret)
        /// </summary>
        private void AssignRoomTypes(System.Random rng)
        {
            int bossLayer = totalLayers - 1;
            int restLayer = totalLayers - 2;
            int secretLayer = totalLayers - 3;
            var encounterRng = new System.Random(seed ^ 0x5F3759DF);

            for (int layer = 0; layer < totalLayers; layer++)
            {
                foreach (var node in map.layers[layer])
                {
                    if (layer == 0)
                    {
                        node.roomType = RoomType.Normal;
                    }
                    else if (layer == secretLayer)
                    {
                        node.roomType = RoomType.Secret;
                    }
                    else if (layer == restLayer)
                    {
                        node.roomType = RoomType.Rest;
                    }
                    else if (layer == bossLayer)
                    {
                        node.roomType = RoomType.Boss;
                    }
                    else
                    {
                        node.roomType = GetRandomRoomType(rng);
                    }

                    PopulateNodeEncounter(node, layer, encounterRng);
                }
            }
        }

        private void PopulateNodeEncounter(RoomNode node, int layer, System.Random rng)
        {
            node.encounterIds.Clear();
            var waveMgr = Game.Gameplay.Combat.EnemyWaveManager.Instance;
            if (waveMgr != null) waveMgr.LoadPresetsIfMissing();

            if (node.roomType == RoomType.Normal)
            {
                int count = layer >= 4 ? 2 : 1; // Tầng 5 trở đi có thể gặp 2 Creep
                for (int i = 0; i < count; i++)
                {
                    if (waveMgr != null && waveMgr.CreepPool != null && waveMgr.CreepPool.Count > 0)
                    {
                        var pick = waveMgr.CreepPool[rng.Next(waveMgr.CreepPool.Count)];
                        if (pick != null) node.encounterIds.Add(pick.EnemyId);
                    }
                    else
                    {
                        node.encounterIds.Add("creep_goblin");
                    }
                }
            }
            else if (node.roomType == RoomType.Elite)
            {
                if (waveMgr != null && waveMgr.ElitePool != null && waveMgr.ElitePool.Count > 0)
                {
                    var pick = waveMgr.ElitePool[rng.Next(waveMgr.ElitePool.Count)];
                    if (pick != null) node.encounterIds.Add(pick.EnemyId);
                }
                else
                {
                    node.encounterIds.Add("elite_orc");
                }
            }
            else if (node.roomType == RoomType.Boss)
            {
                if (waveMgr != null && waveMgr.BossPool != null && waveMgr.BossPool.Count > 0)
                {
                    var pick = waveMgr.BossPool[rng.Next(waveMgr.BossPool.Count)];
                    if (pick != null) node.encounterIds.Add(pick.BossId);
                }
                else
                {
                    node.encounterIds.Add("overlord");
                }
            }
        }

        /// <summary>
        /// Picks a random room type (excluding Boss) with weighted probabilities.
        /// </summary>
        private RoomType GetRandomRoomType(System.Random rng)
        {
            // Weights: Normal 40%, Elite 15%, Rest 15%, Shop 15%, Secret 15%
            int roll = rng.Next(100);
            if (roll < 40) return RoomType.Normal;
            if (roll < 55) return RoomType.Elite;
            if (roll < 70) return RoomType.Rest;
            if (roll < 85) return RoomType.Shop;
            return RoomType.Secret;
        }

        // ─────────────────────────────────────────────
        //  Step 5 – Compute visual positions
        // ─────────────────────────────────────────────

        /// <summary>
        /// Spaces nodes evenly within each layer so the rendering code can use
        /// <see cref="RoomNode.xPosition"/> directly.
        /// </summary>
        private void ComputeXPositions()
        {
            for (int layer = 0; layer < totalLayers; layer++)
            {
                var nodes = map.layers[layer];
                int count = nodes.Count;

                for (int i = 0; i < count; i++)
                {
                    // Spread evenly in 0–1, centered
                    nodes[i].xPosition = count == 1
                        ? 0.5f
                        : (float)i / (count - 1);
                }
            }
        }

        // ─────────────────────────────────────────────
        //  Helpers
        // ─────────────────────────────────────────────

        private void AddEdge(RoomNode from, RoomNode to)
        {
            if (!from.outNodeIds.Contains(to.id))
                from.outNodeIds.Add(to.id);
        }

        private void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
