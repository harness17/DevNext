using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Dev.CommonLibrary.Entity;

/// <summary>ユーザーが過去に設定したパスワードのハッシュ。1 回の変更ごとに 1 行。</summary>
public class UserPreviousPassword
{
    [Key]
    public int Id { get; set; }

    [Required]
    public string ApplicationUserId { get; set; } = string.Empty;

    [ForeignKey(nameof(ApplicationUserId))]
    public virtual ApplicationUser? ApplicationUser { get; set; }

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public DateTime CreateDate { get; set; }
}
