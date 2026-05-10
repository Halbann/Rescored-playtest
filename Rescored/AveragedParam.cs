using System.Collections.Generic;
using System.Linq;

namespace Rescored
{
    public class AveragedParam
    {
        private Queue<float> queue = new Queue<float>();
        private float lastEnqueue;
        public float queueInterval;
        public float window;

        public AveragedParam(float window, float sampleInterval)
        {
            this.window = window;
            this.queueInterval = sampleInterval;
        }

        public void Update(float time, float value)
        {
            if (time - lastEnqueue > queueInterval)
            {
                queue.Enqueue(value);
                while (queue.Count > (window / queueInterval))
                    queue.Dequeue();

                lastEnqueue = time;
            }
        }

        public float Sample() =>
            queue.Count > 0 ? queue.Average() : 0;

        public void Reset() =>
            queue.Clear();
    }
}
