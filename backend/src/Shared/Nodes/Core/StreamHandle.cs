using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AdventureGraph.Shared.Nodes.Core
{
    /// <summary>
    /// Data for a bubble that should be emitted during streaming.
    /// Used by StreamHandle.OnBubble so downstream BubbleNodes can persist them.
    /// </summary>
    public class BubbleEvent
    {
        public string BubbleId { get; set; } = "";
        public string Name { get; set; } = "";
        public Role Role { get; set; }
        public string Content { get; set; } = "";
    }

    /// <summary>
    /// A live string accumulator that can be shared across connected nodes.
    /// Writes from upstream append to the current segment; downstream nodes can subscribe
    /// to receive real-time chunks, segment finish notifications, and bubble events.
    /// When Bubble() is called the current segment is finished and a new segment begins.
    /// </summary>
    public class StreamHandle
    {
        private readonly StringBuilder _buffer = new StringBuilder();
        private readonly List<string> _chunks = new List<string>();
        private readonly List<BubbleEvent> _bubbleHistory = new List<BubbleEvent>();
        private readonly List<string> _segmentHistory = new List<string>();
        private bool _finished;

        /// <summary>
        /// The full accumulated content of the current segment.
        /// </summary>
        public string Content => _buffer.ToString();

        /// <summary>
        /// Whether the stream has finished.
        /// </summary>
        public bool Finished => _finished;

        /// <summary>
        /// Fired for every chunk written after subscription (and replays history on subscribe).
        /// </summary>
        public event Action<string> OnStream;

        /// <summary>
        /// Fired when the current segment ends (via Bubble() or Finish()).
        /// Receives the full content of the finished segment.
        /// </summary>
        public event Func<string, Task> OnSegmentFinish;

        /// <summary>
        /// Fired once when Finish() is called after the last segment ends.
        /// </summary>
        public event Func<Task> OnFinish;

        /// <summary>
        /// Fired for every bubble emitted via Bubble() after subscription (and replays history on subscribe).
        /// </summary>
        public event Func<BubbleEvent, Task> OnBubble;

        /// <summary>
        /// Appends a chunk of text to the current segment and notifies subscribers.
        /// </summary>
        public void Write(string chunk)
        {
            _buffer.Append(chunk);
            _chunks.Add(chunk);
            OnStream?.Invoke(chunk);
        }

        /// <summary>
        /// Ends the current segment (if it has content), emits a bubble event,
        /// then starts a new empty segment.
        /// </summary>
        public void Bubble(BubbleEvent bubble)
        {
            // Finish current segment if it has content
            var segmentContent = _buffer.ToString();
            if (!string.IsNullOrEmpty(segmentContent))
            {
                _segmentHistory.Add(segmentContent);
                _ = InvokeOnSegmentFinishAsync(segmentContent);
            }

            // Clear buffer for next segment
            _buffer.Clear();
            _chunks.Clear();

            // Emit bubble
            _bubbleHistory.Add(bubble);
            _ = InvokeOnBubbleAsync(bubble);
        }

        /// <summary>
        /// Marks the stream as finished. Ends the last segment if it has content,
        /// then notifies subscribers.
        /// </summary>
        public void Finish()
        {
            if (_finished) return;
            _finished = true;

            // Finish last segment
            var segmentContent = _buffer.ToString();
            if (!string.IsNullOrEmpty(segmentContent))
            {
                _segmentHistory.Add(segmentContent);
                _ = InvokeOnSegmentFinishAsync(segmentContent);
            }

            _ = InvokeOnFinishAsync();
        }

        /// <summary>
        /// Subscribes to stream events. Replays all historical chunks, bubbles and finished segments,
        /// then hooks into future events. If already finished, onFinish is invoked immediately.
        /// </summary>
        public void Subscribe(Action<string> onStream, Func<Task> onFinish, Func<BubbleEvent, Task> onBubble = null, Func<string, Task> onSegmentFinish = null)
        {
            foreach (var chunk in _chunks)
                onStream(chunk);
            OnStream += onStream;

            if (onBubble != null)
            {
                foreach (var bubble in _bubbleHistory)
                    _ = InvokeOnBubbleHandlerAsync(onBubble, bubble);
                OnBubble += onBubble;
            }

            if (onSegmentFinish != null)
            {
                foreach (var segmentContent in _segmentHistory)
                    _ = InvokeOnSegmentFinishHandlerAsync(onSegmentFinish, segmentContent);
                OnSegmentFinish += onSegmentFinish;
            }

            if (onFinish != null)
            {
                if (_finished)
                {
                    _ = InvokeOnFinishHandlerAsync(onFinish);
                }
                else
                {
                    OnFinish += onFinish;
                }
            }
        }

        private async Task InvokeOnBubbleAsync(BubbleEvent bubble)
        {
            if (OnBubble == null) return;
            var handlers = OnBubble.GetInvocationList()
                .Cast<Func<BubbleEvent, Task>>()
                .ToArray();
            foreach (var handler in handlers)
            {
                try { await handler(bubble); }
                catch { /* fire-and-forget */ }
            }
        }

        private static async Task InvokeOnBubbleHandlerAsync(Func<BubbleEvent, Task> handler, BubbleEvent bubble)
        {
            try { await handler(bubble); }
            catch { /* fire-and-forget */ }
        }

        private async Task InvokeOnSegmentFinishAsync(string content)
        {
            if (OnSegmentFinish == null) return;
            var handlers = OnSegmentFinish.GetInvocationList()
                .Cast<Func<string, Task>>()
                .ToArray();
            foreach (var handler in handlers)
            {
                try { await handler(content); }
                catch { /* fire-and-forget */ }
            }
        }

        private static async Task InvokeOnSegmentFinishHandlerAsync(Func<string, Task> handler, string content)
        {
            try { await handler(content); }
            catch { /* fire-and-forget */ }
        }

        private async Task InvokeOnFinishAsync()
        {
            if (OnFinish == null) return;
            var handlers = OnFinish.GetInvocationList()
                .Cast<Func<Task>>()
                .ToArray();
            foreach (var handler in handlers)
            {
                try { await handler(); }
                catch { /* fire-and-forget */ }
            }
        }

        private static async Task InvokeOnFinishHandlerAsync(Func<Task> handler)
        {
            try { await handler(); }
            catch { /* fire-and-forget */ }
        }
    }
}
