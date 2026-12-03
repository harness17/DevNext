using Xunit;
using Dev.CommonLibrary.Attributes;
using Microsoft.AspNetCore.Http;

namespace Tests.Common
{
    /// <summary>アップロードファイルのサイズ・拡張子チェックを確かめる。</summary>
    public class FileAttributeTests
    {
        private static IFormFile File(string name, long length)
            => new FormFile(Stream.Null, 0, length, "file", name);

        [Fact]
        public void FileSize_上限以下なら通り超えたら落ちる()
        {
            var attr = new FileSizeAttribute(100);

            Assert.True(attr.IsValid(File("a.txt", 100)));
            Assert.False(attr.IsValid(File("a.txt", 101)));
        }

        [Fact]
        public void FileSize_未選択と複数ファイル()
        {
            var attr = new FileSizeAttribute(100);

            Assert.True(attr.IsValid(null));
            Assert.True(attr.IsValid(new[] { File("a.txt", 10), null!, File("b.txt", 100) }));
            Assert.False(attr.IsValid(new[] { File("a.txt", 10), File("b.txt", 200) }));
        }

        [Fact]
        public void FileTypes_許可した拡張子だけ通す_大文字小文字は区別しない()
        {
            var attr = new FileTypesAttribute("jpg, png");

            Assert.True(attr.IsValid(File("photo.JPG", 1)));
            Assert.True(attr.IsValid(File("icon.png", 1)));
            Assert.False(attr.IsValid(File("doc.pdf", 1)));
            Assert.False(attr.IsValid(new[] { File("a.png", 1), File("b.exe", 1) }));
        }
    }
}
