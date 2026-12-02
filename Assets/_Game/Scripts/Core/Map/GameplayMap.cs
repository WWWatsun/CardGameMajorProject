using UnityEngine;
using System.Collections.Generic;
using System.Text;

namespace Game.Core.Map
{
    public enum RoomType
    {
        // All the nodes available in the room
        Normal,
        Elite,
        Rest,
        Shop,
        Secret,
        Boss
    }

    /// <summary>
    /// A single node on the map, representing one room/encounter.
    /// </summary>
    public class RoomNode
    {
        public string id;
        public int layer;
        public int column;
        public RoomType roomType;

        public List<string> outNodeIds = new List<string>();
        public List<string> encounterIds = new List<string>();

        /// <summary>
        /// Horizontal position used for visual layout (normalized 0–1 range within the layer).
        /// </summary>
        public float xPosition;

        public override string ToString()
        {
            string connections = outNodeIds != null && outNodeIds.Count > 0 ? string.Join(", ", outNodeIds) : "End";
            return $"[{id} | {roomType} (x:{xPosition:F2}) -> {connections}]";
        }
    }

    public class GameplayMap
    {
        public int totalLayers;
        public Dictionary<string, RoomNode> nodes = new Dictionary<string, RoomNode>();
        public List<List<RoomNode>> layers = new List<List<RoomNode>>();

        /// <summary>
        /// Retrieve a node by its id.
        /// </summary>
        public RoomNode GetNode(string id)
        {
            nodes.TryGetValue(id, out var node);
            return node;
        }

        /// <summary>
        /// Get all nodes on a specific layer.
        /// </summary>
        public List<RoomNode> GetLayer(int layerIndex)
        {
            if (layerIndex < 0 || layerIndex >= layers.Count) return new List<RoomNode>();
            return layers[layerIndex];
        }

        /// <summary>
        /// Get the outgoing connections (child nodes) for a given node.
        /// </summary>
        public List<RoomNode> GetConnections(RoomNode node)
        {
            var result = new List<RoomNode>();
            foreach (var childId in node.outNodeIds)
            {
                if (nodes.TryGetValue(childId, out var child))
                    result.Add(child);
            }
            return result;
        }

        /// <summary>
        /// Prints the complete map hierarchy, floors, node types, and connections to the Unity Console.
        /// </summary>
        public void PrintDebug()
        {
            Debug.Log(ToDebugString());
        }

        /// <summary>
        /// Generates a formatted ASCII string showing floors (top to bottom), node types, and connections.
        /// </summary>
        public string ToDebugString()
        {
            var sb = new StringBuilder();
            sb.AppendLine("<b>================ [GameplayMap Debug View] ================</b>");
            sb.AppendLine($"Total Floors: {totalLayers} | Total Nodes: {nodes.Count}");
            sb.AppendLine("<i>(Displayed from Boss / Top floor down to Starting floor)</i>\n");

            // Display from top floor (Boss) down to bottom floor (Floor 1 / index 0)
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                var layerNodes = layers[i];
                string floorTitle = i == layers.Count - 1 ? $"Floor {i + 1} [BOSS]" : $"Floor {i + 1}";
                sb.AppendLine($"<b>[{floorTitle}] (Layer index: {i}, Node count: {layerNodes.Count})</b>");

                for (int c = 0; c < layerNodes.Count; c++)
                {
                    var node = layerNodes[c];
                    string links = (node.outNodeIds != null && node.outNodeIds.Count > 0)
                        ? string.Join(", ", node.outNodeIds)
                        : "None (Boss/End)";

                    sb.AppendLine($"   ├─ Node '{node.id}' | Type: <color=yellow>{node.roomType}</color> | Col: {node.column} (x: {node.xPosition:F2}) -> Out: [{links}]");
                }
                sb.AppendLine();
            }

            sb.AppendLine("<b>=========================================================</b>");
            return sb.ToString();
        }

        public string SerializeToPackedString()
        {
            var sb = new StringBuilder();
            sb.Append(totalLayers);
            sb.Append('|');

            bool firstNode = true;
            for (int l = 0; l < layers.Count; l++)
            {
                var layerNodes = layers[l];
                for (int i = 0; i < layerNodes.Count; i++)
                {
                    var node = layerNodes[i];
                    if (node == null) continue;
                    if (!firstNode) sb.Append(';');
                    firstNode = false;

                    sb.Append(node.id ?? string.Empty);
                    sb.Append(':');
                    sb.Append(node.layer);
                    sb.Append(':');
                    sb.Append(node.column);
                    sb.Append(':');
                    sb.Append((int)node.roomType);
                    sb.Append(':');
                    if (node.outNodeIds != null && node.outNodeIds.Count > 0)
                    {
                        sb.Append(string.Join(",", node.outNodeIds));
                    }
                }
            }

            return sb.ToString();
        }

        public static GameplayMap DeserializeFromPackedString(string packed)
        {
            if (string.IsNullOrEmpty(packed)) return null;

            int sepIdx = packed.IndexOf('|');
            if (sepIdx <= 0) return null;

            if (!int.TryParse(packed.Substring(0, sepIdx), out int parsedTotalLayers) || parsedTotalLayers <= 0)
            {
                return null;
            }

            var result = new GameplayMap { totalLayers = parsedTotalLayers };
            for (int l = 0; l < parsedTotalLayers; l++)
            {
                result.layers.Add(new List<RoomNode>());
            }

            string body = packed.Substring(sepIdx + 1);
            if (!string.IsNullOrEmpty(body))
            {
                string[] nodeTokens = body.Split(';');
                for (int i = 0; i < nodeTokens.Length; i++)
                {
                    string token = nodeTokens[i];
                    if (string.IsNullOrEmpty(token)) continue;

                    string[] parts = token.Split(':');
                    if (parts.Length < 4) continue;

                    string id = parts[0];
                    if (!int.TryParse(parts[1], out int layer) || layer < 0 || layer >= parsedTotalLayers) continue;
                    if (!int.TryParse(parts[2], out int column)) continue;
                    if (!int.TryParse(parts[3], out int roomTypeInt)) continue;

                    var node = new RoomNode
                    {
                        id = id,
                        layer = layer,
                        column = column,
                        roomType = System.Enum.IsDefined(typeof(RoomType), roomTypeInt) ? (RoomType)roomTypeInt : RoomType.Normal
                    };

                    if (parts.Length >= 5 && !string.IsNullOrEmpty(parts[4]))
                    {
                        string[] edges = parts[4].Split(',');
                        for (int e = 0; e < edges.Length; e++)
                        {
                            if (!string.IsNullOrEmpty(edges[e]))
                            {
                                node.outNodeIds.Add(edges[e]);
                            }
                        }
                    }

                    result.layers[layer].Add(node);
                    result.nodes[node.id] = node;
                }
            }

            for (int l = 0; l < result.layers.Count; l++)
            {
                var layerNodes = result.layers[l];
                layerNodes.Sort((a, b) => a.column.CompareTo(b.column));
                int count = layerNodes.Count;
                for (int i = 0; i < count; i++)
                {
                    layerNodes[i].xPosition = count == 1 ? 0.5f : (float)i / (count - 1);
                }
            }

            return result;
        }
    }
}
