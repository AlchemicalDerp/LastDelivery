using System.Collections.Generic;
using UnityEngine;

namespace LastDelivery.UI
{
    /// <summary>
    /// Spoken lines as subtitles, with voice placeholders to come. Lines queue so two people
    /// talking at once don't overwrite each other.
    /// </summary>
    public static class Subtitles
    {
        public struct Line
        {
            public string speaker;
            public string text;
            public float seconds;
        }

        static readonly Queue<Line> Queue = new();
        static Line current;
        static float currentUntil = -1f;

        public static void Show(string speaker, string text, float seconds = 3f)
        {
            Queue.Enqueue(new Line { speaker = speaker, text = text, seconds = seconds });
            if (Queue.Count > 4)
                Queue.Dequeue();
        }

        /// <summary>The line on screen now, if any. Advances the queue.</summary>
        public static bool TryGetCurrent(out Line line)
        {
            if (Time.time >= currentUntil && Queue.Count > 0)
            {
                current = Queue.Dequeue();
                currentUntil = Time.time + current.seconds;
            }
            line = current;
            return Time.time < currentUntil;
        }

        public static void Clear()
        {
            Queue.Clear();
            currentUntil = -1f;
        }
    }
}
