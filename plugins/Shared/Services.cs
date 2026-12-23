// Reads a game ServiceReference the way the HUD does, compiled into each plugin that links it.
using System;
using KingArt.Utils;

namespace Dow4Shared
{
    internal static class Services
    {
        // ServiceReference.Value, falling back to the cached _service when Value throws or is null.
        // valueFailed sees the exception from Value, if any; a null reference returns null.
        internal static T Get<T>(ServiceReference<T> r, Action<Exception> valueFailed = null) where T : class
        {
            if (r == null) return null;
            T v = null;
            try { v = r.Value; }
            catch (Exception e) { valueFailed?.Invoke(e); }
            return v ?? r._service;
        }
    }
}
