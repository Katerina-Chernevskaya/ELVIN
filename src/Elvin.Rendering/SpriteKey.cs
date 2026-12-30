using Elvin.Core;

namespace Elvin.Rendering;

public readonly record struct SpriteKey(Appearance Appearance, AnimationId Clip, int Index, Facing Facing);
