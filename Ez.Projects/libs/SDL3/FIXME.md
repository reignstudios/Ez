# SDL3 wrapper: open issues

## `const` that Ez cannot express

Ez `const` means C `const T *x`: the content is read-only, the pointer can be rebound.
It applies to the whole type, so a `const` on an inner pointer level has no Ez spelling.

- `Library/SDL-GPU.ez:853` `bindGPUVertexStorageBuffers(buffers GPUBuffer*[])`
  C: `SDL_GPUBuffer *const *storage_buffers` (`SDL_gpu.h:3465`). The array of pointers is
  read-only; the buffers are not. Declared without `const`, so Ez accepts writes to the array
  elements inside a wrapper that C would reject. Callers are unaffected.

The same shape appears in SDL functions that are not wrapped yet:
`SDL_BindGPUVertexStorageTextures`, `SDL_BindGPUFragmentStorageTextures`,
`SDL_BindGPUFragmentStorageBuffers`, `SDL_BindGPUComputeStorageTextures`,
`SDL_BindGPUComputeStorageBuffers`, `SDL_WaitForGPUFences`.

## Variadic functions

- `Library/SDL-Log.ez:2-4` `log` and `Library/SDL-StdInc.ez:11-12` `snprintf` are fixed-arity
  overloads of C variadic functions.
