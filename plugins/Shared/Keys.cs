// Keyboard access for our plugins, compiled into each one that links it.
using UnityEngine.InputSystem;

namespace Dow4Shared
{
    internal static class Keys
    {
        // Keyboard.current is stripped in this game build ("Method unstripping failed"); its backing
        // field is a plain read. Null until the Input System has a keyboard.
        internal static Keyboard Current => Keyboard._current_k__BackingField;
    }
}
