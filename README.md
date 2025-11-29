# Ez Programming Language
Ez is a fast, safe, and simple programing language.

## Feature Overview
- Clear memory-management.
- Simple syntax and grammar.
- Designed with Editors in mind.
- Common things are easy to write.
- Built-in Data-Oriented features (ECS).
- Multiple langauge backends (C, LLVM, GLSL, etc).

# Feature Details
Ez has many "common features" such as OOP, but also uncommon ones like a built-in ECS.

## Object Oriented Programming.
Ez's OOP features are pretty straight forward. Most types can be inherited, but come with unique restrictions.
- `inline`: Can NOT be inherited. Represents basic data (pass by copy).
- `struct`: Can be inherited via composition. Represents a structure (pass by ref).
- `aspect`: Can be inherited via composition. Represents a component (pass by ref, stored externally).
- `object`: Can be inherited via polymorphism. Is owned by other instances (pass).
- `entity`: Can be inherited via polymorphism. Can NOT be owned by other instances.

## Entity Component System
Ez has a built-in "component system" available to the follow types: `aspect`, `object`, `entity`

## Code Examples
Basic example:
```ez
init() {
    IO.print("Hello, World!")
}
```
---
Simple example:
```ez
object Person
{
    var me.name Text
    var me.age Years

    init(name Text, age Years = 10) {
        me.name = name
        me.age = age
    }

    func me.greet() {
        IO.print("Hello, I am `me.name`.")
        IO.print("I'm `me.age` years old.)
    }
}

init() {
    # Create some people.
    var bob = Person("Bob")
    var sue = Person("Sue", 32)

    # Call their methods.
    bob.greet()
    sue.greet()
}
```
---
Complex example:
```ez
use Game.Math
use Game.Physics
use Game.Graphics

struct Point
{
    var me.x,y Num
    ...
}

aspect Health
{
    var me.hp Num
    var me.mp Num
    ...
}

object Weapon
{
    var me.ammo Count
    var me.kind enum { Pistol, Rifle, Sniper }
}

entity Player
{
    var me.origin Point
    var me.health Health
    var me.weapon Weapon?
    var me.target Player!
    var everyone List[Player!]

    init() {
        # Set starting point.
        me.origin = Point.random(World.bounds)

        # Add to global list.
        everyone.add(me)
    }

    fini() {
        # Remove from global list.
        everyone.pop(me)
    }

    func me.update(delta Seconds) {
        # Check health level and alert when low.
        if me.health.hp < 0.25 {
            IO.print("My health is low!")
        }

        # Check weapon and target status before use.
        if w = me.weapon? { IO.print("I have `w.ammo` bullets left.") }
        if t = me.target? { IO.print("I'm hunting `t.name`.") }
    }
}

module World
{
    var center Point
    var bounds Bounds
    
    func update(delta Seconds) {
        # Ez comes with built-in ECS iteration.
        all h Health, rb RigidBody {
            if rb.isOutside(bounds) {
                h.takeDamage(5 * delta)
            }
        }
    }
}
```
