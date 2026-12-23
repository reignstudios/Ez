---
title: Trait
description: The planned category for polymorphism. Not implemented yet.
nav_order: 2110
---

# Trait

`trait` is the category planned for polymorphism: one set of functions that several types provide, each in its own way.

## Status

Traits are **planned**. The keyword is reserved and parses, and nothing more works: a type cannot implement a trait yet, and neither the library nor the tests use one. This page has no example for that reason.

The plan is for a trait to list functions, and for a type to supply them with `impl Type as SomeTrait { ... }`. What a trait value stores is still an open question in the specification.

## Until then

- Share behavior between types of one category with [inheritance](Inheritance.md).
- Write one function for many types with [generics](Generics.md).
- There is no downcast, and traits are the intended replacement for one.

## Specification

- [Type categories: `trait`](../../Specification/Types.md#trait)
- [Type categories: Type extensions](../../Specification/Types.md#type-extensions), for the planned `impl Type as SomeTrait`
