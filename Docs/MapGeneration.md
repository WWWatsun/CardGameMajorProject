# Map Generation (`MapGeneration.md`)

The map generation algorithm in *CardGameProject* is inspired by **Slay the Spire**, featuring a layered map with scrollable UI.

## Map Generation Rules

The map uses a grid system (10 floors × 7 nodes wide) and includes **6 Room Types** :
* Normal
* Elite
* Shop
* Rest
* Secret
* Boss

### Floor & Path Constraints
* **First Floor:** Always `Normal` 
* **Midway Point:** Always `Shop` 
* **Second-to-Last Floor:** Always `Rest` 
* **Final Floor:** Always `Boss` 
* **Pathing:** No overlapping/crossover paths allowed between nodes
* **Secret Room Rule:** `Secret` rooms can appear at most once per layer.

---

## Configuration & Room Weights

Room distribution probabilities mirror the weights used in *Slay the Spire*:
* **Normal / Monster:** High base weight for standard progression.
* **Elite:** Scaled by floor progression (more frequent in later halves).
* **Rest / Shop:** Controlled occurrence based on fixed floor constraints and weighted random rolls.
* **Secret:** Low weight, restricted to a maximum of 1 per layer.

---

## Implementation Steps

1. **Grid Initialization:** Create the grid dimensions (10 floors × 7 nodes wide) with a constrained node count of **3–4 active nodes per floor** .
2. **Path Generation:** Execute a random walk from the bottom floor to the top floor to create continuous routes.
3. **Crossover Resolution:** Detect any intersecting path segments and reroute or adjust node connections.
4. **Room Assignment:** Apply fixed room constraints (First, Midway, Rest, Boss), then assign remaining room types using weighted random rolls adhering to the Secret room limit.