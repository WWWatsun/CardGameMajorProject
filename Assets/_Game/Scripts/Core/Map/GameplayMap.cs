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
    }
}
