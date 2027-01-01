using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LestingCraft
{
    public class PlayerProfile : MonoBehaviour
    {
        public const int MaxNicknameLength = 16;
        public string Nickname { get; private set; } = "Player";
        public event Action<string> NicknameChanged;

        void Awake()
        {
            if (string.IsNullOrEmpty(Nickname)) Nickname = "Player";
        }

        public bool SetNickname(string value)
        {
            if (!TryValidateNickname(value, out string normalized, out _)) return false;
            Nickname = normalized;
            NicknameChanged?.Invoke(Nickname);
            return true;
        }

        public static bool TryValidateNickname(string value, out string normalized, out string error)
        {
            normalized = value == null ? "" : value.Trim();
            error = "";
            if (normalized.Length == 0) { error = "Введите никнейм"; return false; }
            if (normalized.Length > MaxNicknameLength) { error = "Никнейм не длиннее 16 символов"; return false; }
            if (!Regex.IsMatch(normalized, @"^[\p{L}\p{N}_]+$"))
            {
                error = "Допустимы буквы, цифры и нижнее подчёркивание";
                return false;
            }
            return true;
        }
    }
}
