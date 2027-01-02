# Card Art Generation Prompt

Use this prompt template to generate consistent card illustrations for any card in `Assets/_Game/ScriptableObjects/Cards/`. Replace `[CARD NAME]`, `[ELEMENT]`, and `[CARD DESCRIPTION]` before running.

---

```markdown
Generate 1 card illustration for the card "[CARD NAME]" (Element: [ELEMENT], Description: "[CARD DESCRIPTION]").

Reference Dimensions & Ratio:
- Inspect `Assets/_Game/Art/UI/Cards/Playing Cards/Play Card Art Placeholder.png` (730×555 px, 4:3 landscape) and match the generated artwork to it.
- Save the final resized PNG to `Assets/_Game/Art/UI/Cards/Playing Cards/Artwork/[Card_Name].png`.

Subject Variety & Elemental Rule:
- Non-Humanoid Rule: Do NOT default to human characters, humanoid figures, hands, or faces. Use an iconic symbolic object, relic, weapon, vessel, living creature / fantasy animal (e.g., beasts, birds of prey, dragons, spirits, wolves, raptors, sea creatures), or magical phenomenon that captures the card's theme. Mix in living creatures and fantasy animals regularly for variety alongside objects and phenomena.
- Name-to-Element Rule:
  - If the card's name clearly references its element (e.g., "Ignite", "Flame Cascade", "Cataclysmic Flare"), the elemental phenomenon (e.g., flames, frost, lightning) MUST appear in the artwork—and it can be ANY color.
  - If the card's name does NOT explicitly mention the element (e.g., "Battle Cry"), you do NOT need literal fire/water/etc.; instead, express the element's nature (fierce fury, burning intensity, momentum) through the subject, shapes, and colors.
- Distinct Color Palette Rule: Every card must use a unique, distinct color palette. Do NOT reuse the same color scheme across cards of the same element (e.g., Fire cards do not all need to be orange-red; use magenta/ruby, sulfur-yellow/chartreuse, cyan/white-hot blue, crimson/brass/teal, etc.).

Composition Rules:
- Strict 1 to 2 Objects Limit: Keep the focal foreground focused, simple, and uncluttered. At most 1 to 2 distinct, iconic hero objects. Avoid excess foreground clutter, chains, or random filler debris.
- Storytelling Environment Background: Place the subject inside a distinct, atmospheric fantasy setting that tells a story about the card (e.g., a scorched battlefield ridge, volcanic caldera rim, shattered obsidian altar, ruined watchtower, ash-swept canyon, etc.)—do NOT use just a plain/abstract colored backdrop with speed lines. Keep the background readable, depth-layered, and slightly less dense than the hero subject so the focal silhouette still pops instantly.
- Framing & Scale (~70% of Canvas): The primary subject must dominate ~70% of the entire image area with comfortable breathing room on all sides.
- Dynamic Placement (Not Dead Center): The subject does NOT have to be placed at dead center. Use dynamic off-center, diagonal, or rule-of-thirds framing when it makes the composition more energetic and compelling.
- No Cropping / Fully Contained: Every main object and key effect must be 100% inside the frame—nothing cut off, touching the edge, or running out of frame.
- Clear, Unobstructed Silhouettes: Each object must have a distinct, instantly readable silhouette that does not merge confusingly or get buried in effect clutter.

Style & Art Direction:
- Vibrant, stylized fantasy illustration blended with richly detailed Western comic book art (use `Assets/_Game/Art/UI/Cards/Playing Cards/Artwork/Cataclysmic_Flare.png` as the target level of ink detail and visual richness).
- High-Detail Ink Linework (Foreground & Background): Very thick, bold, expressive black ink outlines paired with intricate interior detail—fine cross-hatching, feathering, swirling internal contour lines, energy wisps, and surface fissures on the main subject—AND bold black ink lines defining the storytelling background environment (inked terrain, architecture, sky/cloud contours, ink splatters, and graphic hatching framing the scene; never leave the background flat, lineless, or purely painted/airbrushed).
- Rich Texture, Micro-Sparks & Layered Effects: Add small dynamic accent details around the focal subject—flying flecks, ink-splatter dots, drifting embers/sparks, wispy trailing tendrils, and layered overlapping energy arcs—to create motion and visual density without cluttering the core silhouette.
- Heavy, Hard-Edged Black Shading & Multi-Layered Depth: Solid pitch-black shadow shapes in deep crevices, recesses, and outer framing corners with dramatic, high-contrast cel-shading (multiple crisp, layered tonal bands plus an intense luminous core where appropriate—NO flat, simplistic fills or muddy soft airbrushing).
- Vibrant & Saturated Whole-Image Color: Apply the rich, saturated palette across the entire picture—including the background and atmosphere—so it pops dramatically against the heavy black ink linework and shadows.
- Dynamic Small-Card Readability: Strong, punchy focal point with readable shapes tailored for instant recognition at small card-art viewing sizes.

Strict Layout Rules:
- Full-bleed edge-to-edge artwork filling 100% of the 4:3 frame.
- NO card frame, NO borders, NO margins, NO rounded corners, NO text, NO card title, NO numbers, NO UI icons, and NO watermarks.
```
