using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace Asistencia.Models
{
    public class ChatsSession
    {
        [Key]
        public Guid id { get; set; } = Guid.NewGuid();
        [Required]
        public int CourseId { get; set; }
        [ForeignKey("CourseId")]
        public virtual Course Course { get; set; } = null!;
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public virtual ICollection<ChatMessage>? Messages { get; set; }

    }
    public class ChatMessage
    {
        [Key]
        public Guid id { get; set; } = Guid.NewGuid();
        [Required]
        public Guid ChatSessionId { get; set; }

        [ForeignKey("ChatSessionId")]
        public virtual ChatsSession? ChatSession { get; set; }

        [Required]
        public string Role { get; set; }
        [Required]
        public string Content { get; set; }
        [Required]
        public string Mode { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}
