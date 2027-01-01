using System;
using System.Collections.Generic;

namespace LestingCraft
{
    public enum ChatMessageKind : byte { Local, System }

    public sealed class ChatMessage
    {
        public string Sender;
        public string Text;
        public DateTime Timestamp;
        public ChatMessageKind Kind;

        public ChatMessage(string sender, string text, ChatMessageKind kind)
        {
            Sender = sender;
            Text = text;
            Timestamp = DateTime.Now;
            Kind = kind;
        }
    }

    // The transport boundary is intentionally small. A future server transport
    // can be attached without changing the chat panel or message model.
    public interface IChatTransport
    {
        event Action<ChatMessage> MessageReceived;
        void Send(ChatMessage message);
    }

    public sealed class LocalChatTransport : IChatTransport
    {
        public event Action<ChatMessage> MessageReceived;
        public void Send(ChatMessage message) { MessageReceived?.Invoke(message); }
    }

    public sealed class ChatSystem
    {
        public const int MaxMessageLength = 240;
        public const int MaxHistory = 100;
        readonly List<ChatMessage> _history = new List<ChatMessage>();
        readonly IChatTransport _transport;

        public event Action<ChatMessage> MessageReceived;
        public IReadOnlyList<ChatMessage> History => _history;
        public bool IsLocalOnly => true;

        public ChatSystem() : this(new LocalChatTransport()) { }
        public ChatSystem(IChatTransport transport)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _transport.MessageReceived += AddReceived;
        }

        public bool TrySendLocal(string text, string nickname)
        {
            string clean = text == null ? "" : text.Trim();
            if (clean.Length == 0) return false;
            if (clean.Length > MaxMessageLength) return false;
            string safeNickname = string.IsNullOrWhiteSpace(nickname) ? "Player" : nickname;
            // The sender is explicitly marked as local. This is not presented
            // as traffic from another connected player.
            var message = new ChatMessage("Локальный · " + safeNickname, clean, ChatMessageKind.Local);
            _transport.Send(message);
            return true;
        }

        public void AddSystem(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            AddReceived(new ChatMessage("Система", text.Trim(), ChatMessageKind.System));
        }

        public void Clear() { _history.Clear(); }

        void AddReceived(ChatMessage message)
        {
            if (message == null) return;
            _history.Add(message);
            if (_history.Count > MaxHistory) _history.RemoveAt(0);
            MessageReceived?.Invoke(message);
        }
    }
}
