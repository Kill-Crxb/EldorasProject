using UnityEngine;

// The anime hit effects (skill anime-animation-timing): impact frames, focus and speed lines, hit
// sparks, dust and debris, afterimages, colour washes and punch-ins. Each is an AnimeEffect with a few takes, played
// on a hit or a dodge with the AnimeHit that says where and how hard. The AnimeStand demo plays them from a model
// attacking or dodging in the Anime FX Bay; a combatant's juice can play them the same way.
//
// World effects (sparks, dust, afterimages) are seen by everyone. Screen effects (impact frames, lines, washes,
// punch-ins) are view effects: local player only (Juice.md §5), so they go through AnimeScreen.
//
// Presentation only, on render time. Nothing here touches Time.timeScale or animator.speed.

namespace CrabSystem
{
    public struct AnimeHit
    {
        public Vector3 point;
        public Vector3 direction;
        public Vector3 ground;
        public float strength;
        public Transform attacker;
        public Renderer[] subjects;
    }

    public abstract class AnimeEffect : MonoBehaviour
    {
        public abstract int TakeCount { get; }
        public abstract string TakeName(int take);
        public abstract void Play(AnimeHit hit, int take);

        protected static int Wrap(int take, int count) => count == 0 ? 0 : ((take % count) + count) % count;
    }
}
