using Avalonia.Controls;

namespace Mahjong.App
{
    public sealed class GameDialog
    {
        private readonly TaskCompletionSource completion = new();

        public string Title { get; }

        public Control Content { get; }

        public double Width { get; }

        public Window? NativeWindow { get; set; }

        public Task Completion => completion.Task;

        public GameDialog(string title, Control content, double width)
        {
            Title = title;
            Content = content;
            Width = width;
        }

        public void Close()
        {
            NativeWindow?.Close();
            completion.TrySetResult();
        }
    }
}
