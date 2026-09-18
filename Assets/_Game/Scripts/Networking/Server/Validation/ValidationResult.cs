using System;

namespace Game.Networking.Server.Validation
{
    public enum ValidationErrorCode : byte
    {
        None = 0,
        DuplicateActionId = 1,
        RateLimitExceeded = 2,
        PlayerNotFound = 3,
        PlayerIsDead = 4,
        PlayerIsStunnedOrIncapacitated = 5,
        CardNotInHand = 6,
        CardOnCooldown = 7,
        InvalidTarget = 8,
        TargetOutOfRange = 9,
        UnknownActionType = 10
    }

    /// <summary>
    /// Kết quả xác thực một GameAction từ Client.
    /// </summary>
    public readonly struct ValidationResult
    {
        public bool IsValid { get; }
        public ValidationErrorCode ErrorCode { get; }
        public string Reason { get; }

        private ValidationResult(bool isValid, ValidationErrorCode errorCode, string reason)
        {
            IsValid = isValid;
            ErrorCode = errorCode;
            Reason = reason ?? string.Empty;
        }

        public static ValidationResult Success()
        {
            return new ValidationResult(true, ValidationErrorCode.None, string.Empty);
        }

        public static ValidationResult Failed(ValidationErrorCode errorCode, string reason)
        {
            return new ValidationResult(false, errorCode, reason);
        }

        public override string ToString()
        {
            return IsValid ? "Valid" : $"Failed: {ErrorCode} ({Reason})";
        }
    }
}
