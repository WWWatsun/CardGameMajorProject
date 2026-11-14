# PowerPoint-Style View & UI Animation System

A modular, event-driven UI View and Animation System for Unity, inspired by DoozyUI and PowerPoint presentation transitions. Built using **DOTween** and **NaughtyAttributes**.

---

## 🌟 Key Features

1. **Prefab-Driven Views (`UIView`)**:
   - Every screen, popup, HUD, or notification is a standalone prefab.
   - Categorized by **`UILayer`** (`Background`, `Screen`, `HUD`, `Popup`, `Overlay`, `Toast`).
   - Built-in navigation stack with **`Back()`** support and automatic modal dimmers.
   - Input raycast blocking during animations to prevent spam-clicking.

2. **PowerPoint-Style Element Animations (`UIElementAnimator`)**:
   - Attach to any UI element (title headers, cards, buttons, dialog boxes).
   - **Transition Phases**:
     - **In (Entrance)**: Plays when the view opens.
     - **Out (Exit)**: Plays when the view closes.
     - **Idle / Loop (Emphasis)**: Looping pulses, floating breathing effects, or glowing animations.
   - **Multi-Animation per Transition**: Combine Fly-In (Move) + Fade + Scale-pop simultaneously or sequentially.
   - **Timing & Delays**: Configurable startup delay (`startDelay`) per element, just like PowerPoint entrance build-ins.
   - **Animation Sources**:
     - Procedural DOTween tweens (MoveOffset, MoveTo, Fade, Scale, Rotate, Punch, Shake).
     - Unity `AnimationClip` playback sampled directly via DOTween (no complex Mecanim animator controller needed!).
     - ScriptableObject presets (`UIAnimationPresetSO`).

3. **Staggered Sequences (`UIStaggerGroup`)**:
   - Automatically animates child items (e.g. card hands, reward lists, deck builder grids) with cascading delays (e.g., `0.08s` per item).

4. **Event-Driven & Decoupled Navigation**:
   - **Signal / String Bus (`UIEventBus`)**: Trigger views from any script with `UIEventBus.ShowView("DeckBuilder")` or `UIEventBus.TriggerSignal("Combat:Victory")`.
   - **ScriptableObject Channels (`GameEventSO`)**: Drag-and-drop game event assets into the `UIView` inspector.

---

## 🚀 Quick Setup & Usage

### 1. Generate Default Animation Presets
In Unity, click:
> **Tools > UI System > Generate Default PowerPoint Animation Presets**

This automatically creates 12 ready-to-use ScriptableObject presets in `Assets/_Game/ScriptableObjects/UIPresets/`:
- `Preset_FlyIn_Bottom_Bounce`
- `Preset_FlyIn_Top`
- `Preset_FlyIn_Left` / `Preset_FlyIn_Right`
- `Preset_FadeIn_Smooth`
- `Preset_ZoomIn_Bounce`
- `Preset_StampPop_In`
- `Preset_FlyOut_Bottom` / `Preset_FlyOut_Top`
- `Preset_FadeOut_Fast`
- `Preset_ZoomOut`
- `Preset_Pulse_Emphasis_Idle`

---

### 2. Creating a View Prefab

1. Create a UI root GameObject under a Canvas and attach **`UIView`** (or a subclass like `SamplePresentationView`).
2. Set **View ID** (e.g., `VictoryPopup`, `DeckBuilderScreen`).
3. Set **Layer** (e.g., `Screen` or `Popup`).
4. (Optional) In the **Event Triggers** foldout, specify any string signals or `GameEventSO` channels that show/hide this view.

---

### 3. Adding PowerPoint Animations to Elements

1. Select any child UI element (e.g., Title Text, Card Container, OK Button).
2. Attach **`UIElementAnimator`**.
3. In the Inspector:
   - **In Transition**:
     - Drag a preset (e.g., `Preset_FlyIn_Top`) or add custom actions to `customActions`.
     - Set **`Start Delay`** (e.g. Title: `0.0s`, Content: `0.15s`, Button: `0.35s`).
   - **Out Transition**:
     - Drag a preset (e.g., `Preset_FadeOut_Fast` or `Preset_FlyOut_Bottom`).
   - Click the Inspector buttons **[Test Play In]** or **[Test Play Out]** to preview directly!

---

### 4. Animating Lists & Collections (Staggering)

1. Attach **`UIStaggerGroup`** to a container (e.g. Card Hand horizontal layout or Grid).
2. Set `staggerInterval = 0.08f` and `groupStartDelay = 0.2f`.
3. Click **[Collect Child Animators]**.
4. When the parent `UIView` opens, each child card will cascade in sequentially!

---

### 5. Triggering Views from Gameplay Code

From any combat, network, or gameplay script:

```csharp
using Game.Presentation.UI.ViewSystem;

// 1. Show a screen or popup:
UIEventBus.ShowView("CardInspector", cardData);

// 2. Hide a view:
UIEventBus.HideView("CardInspector");

// 3. Toggle a view:
UIEventBus.ToggleView("PauseMenu");

// 4. Trigger custom gameplay signals that views listen to:
UIEventBus.TriggerSignal("Combat:Victory");
```

To support back buttons (e.g. Android back button or Escape key):
```csharp
if (Input.GetKeyDown(KeyCode.Escape))
{
    UIViewManager.Instance.Back();
}
```
