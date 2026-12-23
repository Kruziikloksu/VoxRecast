using System;
using System.Threading.Tasks;

namespace VoxRecast
{
    // All transitions run on the form's synchronization context. Each stage keeps
    // submission order, but the next recognition never waits for the speaker.
    internal sealed class SpeechQueue
    {
        Task decodeTail = Task.CompletedTask;
        Task playTail = Task.CompletedTask;
        int generation;
        public int Decoding { get; private set; }
        public int ListeningQueue { get; private set; }
        public bool Active => Decoding + ListeningQueue != 0;
        public event Action Changed;
        public event Action<Exception> Failed;

        public void Add(Func<Task<string>> recognize, Action<string> show, Func<string,Task> speak)
        {
            Decoding++;
            decodeTail = Decode(decodeTail, generation, recognize, show, speak);
            Changed?.Invoke();
        }

        async Task Decode(Task previous, int token, Func<Task<string>> recognize,
            Action<string> show, Func<string,Task> speak)
        {
            await Task.Yield();
            await previous;
            if (generation != token) return;
            try
            {
                string text = await recognize();
                if (generation != token) return;
                show?.Invoke(text);
                if (speak != null && !string.IsNullOrWhiteSpace(text))
                {
                    ListeningQueue++;
                    playTail = Play(playTail, token, text, speak);
                }
            }
            catch (Exception error)
            {
                if (generation == token) Failed?.Invoke(error);
            }
            finally
            {
                if (generation == token) { Decoding--; Changed?.Invoke(); }
            }
        }

        async Task Play(Task previous, int token, string text, Func<string,Task> speak)
        {
            await Task.Yield();
            await previous;
            if (generation != token) return;
            try { await speak(text); }
            catch (Exception error)
            {
                if (generation == token) Failed?.Invoke(error);
            }
            finally
            {
                if (generation == token) { ListeningQueue--; Changed?.Invoke(); }
            }
        }

        public void Clear()
        {
            generation++;
            Decoding = ListeningQueue = 0;
            decodeTail = playTail = Task.CompletedTask;
            Changed?.Invoke();
        }
    }
}
