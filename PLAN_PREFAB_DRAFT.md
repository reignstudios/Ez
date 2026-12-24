# Prefabs - DRAFT
This document outlines a rough sketch of the "prefabs" design goals. "Prefabs" is not a unique element (such as a keyword), but a collection of connecting features which together build towards the idea of "editor driven development" with Ez compiler lib as a critical component at both ends (human-editing/project-layout and compilation library).

### Observations:
- In game development most "Game Engines" (runtime file editors) base much of their design around and "editing" and therefor the fundamental "tree structure" is a hightly abstracted base sprawled accross the heap due to it's dynamic nature, ultimately in service to "editability" more than any real need to change each part. Eg, a "parent-child tree" where each is either a OOP-node or a transform + "component shell" layer (again, a fundamentally dynamic structure).
- The OOP-version (Godot) is arguably better then the component-version (Unity) because it inlines more memory and allows direct field access within scripts, simplifying structural abstractions. However the tree itself is still fundamentally dynamic in nature, with nodes requiring fundamentlly dynamic-dispatch passes across it's surface for logic updates.
- This is despite the vast majority of engine 'prefabs' are static in nature. Godot's (correct) flat-tree design for `Skeleton3D` nodes are much better than Unity's' "inject into the prefab tree", but both have supporting tree-structure which itself rarely changes, and the points at which it does are often "bucket nodes" mimicing a `List<Thing>` design (ie, design with the express goal of "containing a flexible number of this thing").
- Game engine scene-trees closely resemble single-ownership type structures. Example:
	```C
	struct Parent {
		struct {
			struct { ... } grandchild;
		} child;
	};
	```
	The fundamental contact similarity here is **lifetime** and **ownership root**. The above C code resembles Godot's `Node.parent`/`children` and `top` properties.
- Most ECS engines today aren't written on top of first-class features.. so they are "flexible by nessesity". Ez's ECS is NOT and aims to reap as much performance benefit from that fact as possible. We build "archetypes" at compile-time and have the luxery of understanding to full picture of a **type structure** directly in the component responsible to building binary in it's most compact form. 

### Questions:
- Can we make flatten a prefab's node-graph into a type structure?
- Can we minimize this binary to it's smallest practical point so that every "game object" is as light as a medium-sized pooled heap type?
- Does have the structure at compile-time allow us to build-out Look-up-Tables (LUT) for each type's sub-structure index offset/stride to also share this "data compaction" to the `aspect` arrays as well?
- **Answer**: Yes to all 3.

### Ez designs in service of that idea:
- Ez divides modules across multiple files via `-` separation. This means adjacent files naturally share each-other's namespace. Theoretically an "Editor" (or any 3rd-party) could-- if capable of understand the internal structure of the module itself --generate file adjacent to human/agent-crafted files and inject data both parties share. *This includes `.ini` config files*.
- Ez uses `impl T` blocks to allow definitions to be split apart across files, while declaring a type's "main definition" a single authoritative location. This means an Editor generating temporary files can either be the "type controller" (generated file contains "main definition") or simply extension (generated file contains `impl` blocks).

### Ez designs missing:
Ez can't model complex sub-structure "in place" like C can.. not does C do a good job at this syntactically either, but at least it's possible there. What Ez needs is some way to modell "anonymous `piece` sub-structure", and for each of those `piece` parts to have their own isolated `aspect` "fields". The way I've been imagining this is something like:
```Ez
# Game-Player.z <-- NOTE: Human/Agent written file.

entity Player
{
	var me.name Text        # Normal field.
	var me.place Place3D    # Aspect field.
	var me.motion Motion3D  # Aspect field.
	
	def me.leftArm = me.body.chest.leftArm
	def me.rightArm = me.body.chest.rightArm
	
	var me.body piece {         # Anonymous field -- shorthand: `var me.body { ... }`
		var me.armor Armor      # Normal field.
		var me.place Place3D    # Aspect field.
		var me.motion Motion3D  # Aspect field.
		var me.chest {          # Ananymous field.
			# Here `it` is compiler-shorthand for `me.body.chest`
			var it.leftArm { ... }
			var it.rightArm {
				var it.holding Bool     # Normal field.
				var it.place Place3D    # Aspect field.
				var it.motion Motion3D  # Aspect field.
				func it.grab() {
					# Here `it` is compiler-shorthand for `me.body.chest.rightArm`
					it.holding = true
					it.playGrab() # <-- NOTE: See below (engine supplied function)
				}
			}
		}
	}
	
	func me.update()
	{
		# This is type-defined shorthand for `me.body.chest.rightArm.isHolding`:
		if me.rightArm.isHolding { ... }
		
		# This comes from Editor-generated type-structure (see below).
		if me.currentQuest { ... }
		if me.gizmo.isOn and Game.isDebug { ... }
	}
}
```
```Ez
# Game-Player-gen.z <-- NOTE: Generated by Rain Editor.

impl Player
{
	var me.currentQuest Quest?
	var me.inventoryItems List<Item>
	
	var me.gizmo {
		var it.isOn Bool
		var it.place Place3D
		var it.mesh MeshInstance3D
		var it.shape ShapeInstance3D
	}
	
	# We can also extend sub-structure!
	impl me.body { ... }
	impl me.body.chest.rightArm
	{
		func it.playGrab() { # <-- engine supplied function!
			...
		}
	}
	
	# We can even add constructors!
	init(quest Quest) { ... }
	init fromFile(path Path) { ... }
	init asElf = ...
	init asDarf = ...
}
```

Now, this covers a lot of random small ideas.. but hte key take-aways are:
- `def me.thing = ...` for "shorthand alias" (injected expression with guards and proper resolve).
- `it` as a "shorthand" for a `me.` chain. The `me` is actually the bit being passed around, `it` is just sugar.
- Engine works together with user (human/agent) on type-structure directly. Editor would be able to get AST information "at a glance" (use Ez compiler lib as reflection-tool) and build out (again, via Ez lib) the adjacent file. These files can also have their own `.ini` config files, and that itself can carry a lot of sharable meta-data within very easy reach. Which leads into the next aspect of the "prefab design" idea...

## Global $ID for asset-managment.
A big problem with having editors and users "work together on code" is that editors are messy and code is not. Editors want freedom to move files around at whim, while code wants exacting name structure. Both for good reason.
Game Engines today use GUIDs associated with "Resource" a project contains.. but here, due to compile-time information, we can actually take this an entire step forward and give **ANY EXPRESSION** a "shared ID database" and special compiler injection syntax. My proposal: Use `$ID"..."` as a "expression replacement by ID" and all `.ini` files or `@ID("...")` attributes to declare exactly what those IDs are in a way tha Ez compiler itself understand, and can expose to the Editor to view and modify.

Combine with direct AST-editing functions, any editor could then use Ez compiler lib as a direct asset tool to connect build out "portions" of entire sections of code from modules and types to supplying implimentations to user-calls. This, btw, is the main reason the Ez-backend needs to be maintained and well-tested coming up. The compiler's Ez backend isn't just a compiler-debugging utility backend but one that is used by engines to use Ez in this way.

## How do `piece` types contain `aspect` fields?
This is a critical part of the design. In order for "types" to mimic a "scene tree" each section needs to have not just it's own state but it's own *components* as well. The "niave solution" here would just be to give each `piece` an `index` (when needed) and have them manage their own lists.. but one observation from earlier opens the doorway to a potentially much faster solution: `me.index + <it>.offset` where `<it>.offset` here represents compile-time known offsets from `object`/`entity` index.. by calculating the `aspect` fields used by each sub-structure field (and `piece` components hopefully) upwards to "index point". In theroy you can find the per-field offsets of every `it` aspect this way.

Even if there was some roadblock to a pure-comptime solution there always exists the option to store it as static readonly program memory. So the real questions is how much memory does this actually save? Considering we can technically treat ALL `aspect` fields as nothing but getters/setters it would mean NOTHING is stored per-aspect-field, just the single index per-object/entity. Considering this would the main way to build "game object structure" that means you're effectively only storing the instance's "real value fields" as per-instance size. You trade a lot of memoy bandwidth for a single additional offset ADD of `index` at each lookup.. which considering memory-is-often-king when it comes to performance, that's probably a pretty decent trade.

## Closing Notes.
All of this has been speculation and theory up to this point, so I'm really look to "serious design flaws" but also "fresh ideas" on how to solve things and fit around Ez's existing design features as best possible. Worst case scenerio is that something is fatally wrong with this concept and we just impliment a more traditional ECS + SceneTree structure, but I'm really hope to be able to utilize the fact our ECS is first-class in a clever way to maximize entity throughput. Especially considering the natural pooling nature of our heap-types now function as "obese types" and the "lifetime root" of all substructer... eg, a "prefab"

Also note: I'm **NOT** really talking about "Skeleton Structure" though that's an intersting idea to consider and we should give it all due consideration. That "bones data" might be better modelled as it's own internal aspect data.. but I'm not 100% clear what is the best here.

Obviously there are normal serilization aspect of this too, and a "dynamic structure stored to disk" is still going to be a very common thing. It's just now normal `List<Thing>` slots are the "intented to be dynamic" slot everyone just uses a "Things" scene-tree node for today.
