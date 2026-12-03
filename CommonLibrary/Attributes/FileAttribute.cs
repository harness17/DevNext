using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Dev.CommonLibrary.Attributes;

/// <summary>
/// アップロードファイルの入力チェックの共通部分。
/// 単体（IFormFile）と複数（IFormFile[]）のどちらにも付けられ、未選択なら OK とする。
/// </summary>
public abstract class UploadFileValidationAttribute : ValidationAttribute
{
    public Type? ResourceType { get; set; }
    public string? ResourceName { get; set; }

    public override bool IsValid(object? value) => value switch
    {
        IFormFile one => Accepts(one),
        IFormFile[] many => many.Where(f => f is not null).All(Accepts),
        _ => true,
    };

    /// <summary>ファイル 1 つが条件を満たすか。</summary>
    protected abstract bool Accepts(IFormFile file);
}

/// <summary>ファイルサイズの上限チェック（既定 2MB）。</summary>
public class FileSizeAttribute : UploadFileValidationAttribute
{
    public FileSizeAttribute(long MaxSize = 2 * 1024 * 1024)
    {
        this.MaxSize = MaxSize;
    }

    /// <summary>上限（バイト）。</summary>
    public long MaxSize { get; set; }

    protected override bool Accepts(IFormFile file) => file.Length <= MaxSize;
}

/// <summary>拡張子のチェック。"jpg,png" のようにカンマ区切りで許可する拡張子を渡す（大文字小文字は区別しない）。</summary>
public class FileTypesAttribute : UploadFileValidationAttribute
{
    private readonly HashSet<string> _allowed;

    public FileTypesAttribute(string types = "")
    {
        this.types = types;
        _allowed = types.Split(',')
            .Select(t => t.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>コンストラクターで渡した文字列そのまま（エラーメッセージの表示用）。</summary>
    public string types { get; set; }

    protected override bool Accepts(IFormFile file)
        => _allowed.Contains(Path.GetExtension(file.FileName).TrimStart('.'));
}
