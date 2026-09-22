using System;

namespace SysML
{
    public sealed class SysML_CommentBlock : SysML_Block
    {
        public SysML_CommentBlock(string name, string commentText, string? author = null)
            : base(SysML_BlockTypeEnum.Comment, name, commentText)
        {
            Author = author;
            LastReviewedOn = DateTimeOffset.UtcNow;
        }

        public string CommentText
        {
            get => Description ?? string.Empty;
            private set => UpdateDescription(value);
        }

        public string? Author { get; private set; }

        public DateTimeOffset? LastReviewedOn { get; private set; }

        public void UpdateComment(string text, string? author = null)
        {
            CommentText = text;
            Author = author ?? Author;
            LastReviewedOn = DateTimeOffset.UtcNow;
            Touch();
        }

        public void MarkReviewed(DateTimeOffset? reviewedOn = null)
        {
            LastReviewedOn = reviewedOn ?? DateTimeOffset.UtcNow;
            Touch();
        }
    }
}
