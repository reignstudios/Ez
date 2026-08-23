# Ez Programming Language
Ez is a fast, safe, and simple programing language.

## Features Overview
- Performance focused design.
- Unique memory-management model.
- Simple syntax and common features.
- Designed for core systems and scripts.
- Built-in Data Oriented Design features (ECS).
- Multiple output backends (C, LLVM, GLSL, etc).

# Design Goals and Philosophy
Ez is designed to be simple to read, write, and understand. It's a "performance focused" langauge with strong-typing, native compilation and runtime-free execution. It provide multiple features to batch memory and minimize heap-sprawl. It uses type-bases which can be situationally refined by the author or automated by the compiler.

Outside of Ez's unique memory-management and built-in ECS, we do not try to "reinvent the wheel".. rather the goal is to provide a polished set of "tried and true" features in a sane middle-ground package somewhere between cumbersome low-level systems langauges (such as C and Rust) and invasive high-level languages (such as C# and Java).

Ez's memory-management is simple, safe, deterministic and semi-automatic. There is NO heavy tracing like Garbage Collected languages, but it's also much easier to use than unsafe systems like C/C++ and far less cumbersome than Rust's mutability rules, borrow-checker, and lifetime variables. It's has both the throughput performance benefits of a GC's "forget about it" design without the complex invasive cost of Stop-the-World heap scans and stack/register shenanigans.

## Entity Component System
Ez has a built-in "component types" defined via the `aspect` keyword. These allow `object` and `entity` types to define SoA (System of Array) member vars which "feel" like normal members but are stored internally as adjacent continuous lists and can be iterated over abstractly via the `all` keyword. Example:
```ez
aspect Foo { ... }
aspect Bar { ... }

object A {
    var me.id Int # Normal member.
    var me.foo Foo # Component member.
}

object B {
    var me.foo Foo
    var me.bar Bar
}

init() {
    all f Foo { ... } # Iterates over both `A` and `B` apsects.
    all f Foo, b Bar { ... } # Iterates over `B` aspects only.
}
```

## Object Oriented Programming.
Ez includes both composite "inheritance" (eg, mixin without down-casting) and normal polymorphic inheritance (standard single-parent vtables). Most types can be inherited, but come with type-specific restrictions.
- `struct`: Represents a structure - Composite inheritance. Pass by value.
- `aspect`: Represents a component - Composite inheritance. Pass by reference.
- `object`: Represents an owned instance - Polymorphic inheritance. Pass by reference.
- `entity`: Represents an independent instance - Polymorphic inheritance. Pass by reference.

Example:
```ez
struct Packet {
    var me.sent Time
    func me.reset() { ... }
}

object Animal {
    var me.age Years
    func me.eat() { ... }
}

struct NetData Packet { ... }
object Person Animal { ... }

init() {
    # Both types can use base vars and functions.
    var data = NetData(...)
    var guy = Person(...)
    
    data.sent = Time.now
    data.reset()
    
    guy.age = 45
    guy.eat()
    
    # Only object types can use base pointers.
    var p Packet = data # ERROR: Incompatable type.
    var a Animal = guy # WORKS: Polymorphic type.
}
```

## Code Examples
Hello World:
```ez
func main(): IO.print("Hello, World!")
```
---
Simple Example:
```ez
struct Thing
{
    var me.name Text
    var me.value Int
}

func main()
{
    var things = List<Thing>(
        Thing("A", 123),
        Thing("B", 456)
    )
    
    for t = things.each() {
        IO.print("Thing `t.name`: `t.value`")
    }
}
```
---
Objects example:
```ez
object Person
{
    var me.name Text
    var me.age Years

    init(name Text, age Years = 10)
    {
        me.name = name
        me.age = age
    }

    func me.greet()
    {
        IO.print("Hello, I am `me.name`.")
        IO.print("I'm `me.age` years old.)
    }
}

func main()
{
    # Create some people.
    var bob = Person("Bob")
    var sue = Person("Sue", 32)

    # Call their functions.
    bob.greet()
    sue.greet()
}
```
---
Entities example:
```ez
using Game.Math
using Game.Physics
using Game.Graphics

struct Vec2
{
    var me.x Num
    var me.y Num
    ...
}

aspect Life
{
    var me.hp Num = 1.0
    var me.mp Num
    ...
}

aspect Place2D { ... }
aspect Motion2D { ... }

object Weapon
{
    var me.mags Count
    var me.kind enum {
        Pistol,
        Rifle,
        Sniper
    }
    ...
}

entity Player
{
    var me.name Text
    var me.index Index
    var me.target Player!
    var me.weapon Weapon?
    
    var me.life Life
    var me.shape Shape2D
    var me.place Place2D
    var me.motion Motion2D
    
    def moveSpeed = 14.2
    def turnSpeed = 11.3

    init(name Text, index Index)
    {
        # Setup player name.
        me.name = name
        me.index = index
        
        # Start with random position and speed.
        me.place.world_position = Vec2.random(World.bounds)
        me.motion.linear_velocity = Vec2.random(moveSpeed)
    }

    func me.update(delta Seconds)
    {
        # Aspects can be used directly.
        if me.health.hp < 0.25 {
            IO.print("My health is low!")
        }

        # Required to check optional and weak vars before use.
        if me.target! { IO.print("I'm hunting `me.target.name`.") }
        if me.weapon? { IO.print("I have a `me.weapon.kind.to(Text)`.") }
        
        # Move player via gamepad.
        if me.index.isWithin(Input.gamepads) {
            var gamepad = Input.gamepads[me.index]
            me.motion.linear_velocity += gamepad.leftJoystick.value * (moveSpeed * delta)
            me.motion.angular_velocity += gamepad.rightJoystick.value * (turnSpeed * delta)
        }
    }
}

module World
{
    var center Point
    var bounds Bounds
    
    func update(delta Seconds)
    {
        # Move every place by corresponding motion.
        all p Place2D, m Motion2D
        {
            p.world_position += m.linear_velocity * delta
            p.world_rotation += m.angular_velocity * delta
        }
        
        # Make every living thing take damage outside bounds.
        all l Life, p Place2D, s Shape2D
        {
            if p.isOutside(s, bounds) {
                l.takeDamage(5 * delta)
            }
        }
    }
}
```
