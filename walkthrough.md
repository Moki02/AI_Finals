# Auto Battler — Walkthrough

## What Was Built

13 new files for a 4v4 auto battler using NavMesh AI and behavior trees:

### Scripts (`Assets/Scripts/`)

| File | Purpose |
|------|---------|
| [BehaviorTreeBase.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/BehaviorTreeBase.cs) | Abstract BT framework (Selector, Sequence, ActionNode) + shared helpers |
| [UnitStats.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/UnitStats.cs) | Per-unit health, damage, cooldowns, death logic |
| [BattleManager.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/BattleManager.cs) | Singleton team registry + enemy/ally queries |
| [TeamHighlight.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/TeamHighlight.cs) | Red/green tint via `MaterialPropertyBlock` |
| [UnitAnimator.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/UnitAnimator.cs) | Drives Animator (isWalking, Attack, Death) |
| [HealthBarUI.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/HealthBarUI.cs) | World-space health bar, appears on first damage |
| [WarriorAI.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/WarriorAI.cs) | Melee brawler — attack > chase > idle |
| [WizardAI.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/WizardAI.cs) | Ranged glass cannon — flee > attack > chase > idle |
| [MonkAI.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/MonkAI.cs) | Tank — highest HP, lowest damage |
| [RangerAI.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/RangerAI.cs) | Kiting archer — kite+shoot > attack > chase > idle |
| [Projectile.cs](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Scripts/Projectile.cs) | Flies toward target, deals damage, self-destructs |

### Shaders (`Assets/Shaders/`)

| File | Purpose |
|------|---------|
| [MagicProjectile.shader](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Shaders/MagicProjectile.shader) | Glowing pulsing orb with fresnel rim (Wizard) |
| [ArrowProjectile.shader](file:///c:/Users/creep/Documents/Unity/AI_Finals/Assets/Shaders/ArrowProjectile.shader) | Elongated trail glow with flicker (Ranger) |

---

## Recommended Unit Stats

Set these in each unit's `UnitStats` component in the Inspector:

| Class | Max HP | Attack Damage | Attack Range | Attack Cooldown | Nav Speed |
|-------|--------|---------------|--------------|-----------------|-----------|
| **Warrior** | 150 | 20 | 2.5 | 1.2s | 4.0 |
| **Wizard** | 70 | 30 | 12 | 2.0s | 3.0 |
| **Monk** | 250 | 8 | 2.5 | 1.5s | 3.5 |
| **Ranger** | 100 | 18 | 10 | 1.0s | 4.5 |

---

## Unity Editor Setup Guide

### 1. Create the BattleManager

1. Create an **empty GameObject** → name it `BattleManager`.
2. Attach the `BattleManager` script.

### 2. Set Up the Ground & NavMesh

> [!WARNING]
> **Important NavMesh Settings** to avoid the "invalid vertex data" error on the characters:
> In your `NavMeshSurface` component, change **Collect Objects** to **Current Object Hierarchy** (if the surface is only on the ground) OR assign the ground a specific Layer (e.g., "Ground") and set the NavMeshSurface **Include Layers** to only that layer.

1. Create a **Plane** (or use `Ground_01` from SimpleNaturePack) scaled to ~`(10, 1, 10)` and make sure it is marked as **Static** in the top right.
2. Add a **NavMeshSurface** component to the ground → click **Bake**.

### 3. Place Units (manually, 5 of each per team)

For each unit (e.g., Wizard):
1. Drag the FBX model from `Assets/RPG Characters - Nov 2020/FBX/` into the scene.
2. **CRITICAL**: Make sure the unit GameObject is **NOT marked as Static** (top right of Inspector), otherwise the NavMesh baker tries to bake the rigged character meshes and fails.
3. Add these components:
   - **NavMeshAgent** (set speed to match the class)
   - **UnitStats** (set stats per the table above)
   - **TeamHighlight** (set `Team` to Green or Red)
   - **HealthBarUI**
   - **UnitAnimator** (requires an Animator — see below)
   - The matching AI script: `WarriorAI`, `WizardAI`, `MonkAI`, or `RangerAI`
3. Place **Green team** on the left, **Red team** on the right, facing each other.

### 4. Create Animator Controllers

Because the animations are now **hard-coded** in `UnitAnimator.cs`, the Animator Controller setup is incredibly simple!

For each class (Warrior, Wizard, Monk, Ranger):
1. **Right-click → Create → Animator Controller** and name it (e.g., `WarriorController`).
2. Open the Animator window and **drag the 4 animation clips** from the character's FBX file directly into the window.
3. **Rename the states** to match these exact strings (case-sensitive):
   - `Idle` (Right-click and set as Default State)
   - `Walk`
   - `Attack`
   - `Death`
4. **NO transitions or parameters are needed!** The `UnitAnimator` script uses `animator.CrossFade("StateName")` to jump directly to the right animation.
5. Make sure the `Attack` animation clip itself is set to **NOT loop** (uncheck Loop Time in the FBX animation settings), while `Idle` and `Walk` should be looping.
6. Finally, assign the Animator Controller to the `Animator` component on the unit in the scene.

### 5. Create Shader Materials (for Wizard & Ranger)

1. **Wizard**: `Right-click → Create → Material` → set shader to `Custom/MagicProjectile`. Set `_BaseColor` to green or red. Assign to `WizardAI.magicProjectileMaterial`.
2. **Ranger**: Same process with `Custom/ArrowProjectile`. Assign to `RangerAI.arrowMaterial`.

> [!TIP]
> If you skip this step, the projectiles will still work with a fallback emissive colour based on team.

### 6. Press Play!

- Units auto-detect enemies via BattleManager.
- Health bars appear on first damage.
- One team wins when all opposing units die.
