using System;
using UnityEngine;

namespace TL365
{
    public interface IHearNoise { void Hear(Noise noise, float strength); }

    public readonly struct Noise
    {
        public readonly Vector3 Position;
        public readonly float Radius;      // metres in open air
        public readonly GameObject Source;
        public readonly string Tag;
        public Noise(Vector3 p, float r, GameObject s, string tag) { Position = p; Radius = r; Source = s; Tag = tag; }
    }

    /// All sound that enemies can hear goes through here. One table, one tuning place.
    public static class NoiseSystem
    {
        public const float Crouch = 1.5f, Walk = 4f, Run = 14f;
        public const float Siphon = 6f, Trunk = 8f, Hood = 10f, CarDoor = 12f, TyreSwap = 15f, Repair = 15f;
        public const float CrankFail = 25f, GarageBreak = 30f, EngineStart = 40f, Idle = 20f, Driving = 55f, Horn = 80f;
        public const float FlatTyreMultiplier = 1.3f;   // 55 m -> 71.5 m
        public const float WallMuffle = 0.55f;          // a wall in between keeps 55% of the radius

        public static event Action<Noise> Emitted;      // UI ring, debug, Rafiq

        // A registry, not OverlapSphere: a fixed hit buffer would silently drop enemies in a crowded street.
        static readonly System.Collections.Generic.List<Component> Listeners = new System.Collections.Generic.List<Component>();
        public static void Register(Component listener) { if (!Listeners.Contains(listener)) Listeners.Add(listener); }
        public static void Unregister(Component listener) => Listeners.Remove(listener);

        public static void Emit(Vector3 position, float radius, GameObject source, string tag)
        {
            var noise = new Noise(position, radius, source, tag);
            Emitted?.Invoke(noise);
            for (int i = Listeners.Count - 1; i >= 0; i--)
            {
                var listener = Listeners[i];
                if (!listener) { Listeners.RemoveAt(i); continue; }
                if ((listener.transform.position - position).sqrMagnitude > radius * radius) continue;
                if (source != null && listener.transform.IsChildOf(source.transform)) continue;
                Vector3 ear = listener.transform.position + Vector3.up * 1.5f;
                float reach = radius;
                if (Physics.Linecast(position + Vector3.up, ear, out var block, ~0, QueryTriggerInteraction.Ignore)
                    && !block.transform.IsChildOf(listener.transform)
                    && (source == null || !block.transform.IsChildOf(source.transform)))
                    reach *= WallMuffle;
                float d = Vector3.Distance(position, listener.transform.position);
                if (d <= reach) ((IHearNoise)listener).Hear(noise, 1f - d / reach);
            }
        }
    }
}
