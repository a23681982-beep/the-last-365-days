using UnityEngine;

namespace TLD
{
    /// Beat lists for the attack set pieces, written as data so a set piece is a list and
    /// not a script. A01 The Neighbor is the first one the player meets (Day 2).
    ///
    /// GDD section 8: A01 The Neighbor, interaction "hold still", failure "Nadia grabs;
    /// lose HP". Nothing here can end the run: a failed beat costs health and the encounter
    /// carries on, which is what makes it a scene rather than a fail screen.
    public static class AttackSetPieces
    {
        public static Encounter.Beat[] A01()
        {
            return new Encounter.Beat[]
            {
                Beat(Encounter.Mode.Watch, 2.6f, "Someone is in the room.", 0f, null),
                Beat(Encounter.Mode.HoldStill, 6.0f, "Don't move.", 12f, "A01_grabbed"),
                Beat(Encounter.Mode.HoldStill, 5.0f, "She is listening.", 12f, "A01_grabbed"),
                Beat(Encounter.Mode.Watch, 2.2f, "She goes back to the window.", 0f, "A01_survived")
            };
        }

        static Encounter.Beat Beat(Encounter.Mode mode, float seconds, string prompt, float hp, string flag)
        {
            Encounter.Beat b = new Encounter.Beat();
            b.mode = mode;
            b.seconds = seconds;
            b.prompt = prompt;
            b.failCostHP = hp;
            b.failFlag = flag;
            return b;
        }
    }

    /// Plays A01 once, when Adam is inside the house after dark.
    public class NeighborTrigger : MonoBehaviour
    {
        static bool fired;
        bool armed = true;

        public static void Build()
        {
            GameObject go = new GameObject("A01Trigger");
            go.transform.position = new Vector3(-20f, 1.2f, 11.7f);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(4.6f, 2.6f, 3.6f);
            bc.isTrigger = true;
            go.AddComponent<NeighborTrigger>();
        }

        void OnTriggerEnter(Collider other)
        {
            if (fired || !armed) return;
            if (other == null) return;
            if (!other.name.ToLowerInvariant().Contains("adam")) return;
            if (!DayClock.Night) return;

            fired = true;
            armed = false;
            Encounter.Play(AttackSetPieces.A01());
            RafiqAudio.Growl(0.4f);
            Debug.Log("[TLD] A01 The Neighbor started.");
        }
    }
}
