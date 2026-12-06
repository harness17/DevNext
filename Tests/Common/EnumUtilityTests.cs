using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Dev.CommonLibrary.Attributes;
using Dev.CommonLibrary.Common;
using Xunit;

namespace Tests.Common
{
    /// <summary>
    /// EnumUtility と SelectListUtility（Enum からドロップダウンを作る共通関数）のテスト。
    /// </summary>
    public class EnumUtilityTests
    {
        private enum Fruit
        {
            [Display(Name = "りんご", Order = 3)]
            [SubValue("A01")]
            [Description("赤い果物")]
            Apple = 1,

            [Display(Name = "バナナ", Order = 1)]
            [SubValue("B01")]
            Banana = 2,

            [Display(Name = "みかん", Order = 2)]
            Orange = 3,

            // 属性なし
            Grape = 4,
        }

        // ─── EnumUtility ──────────────────────────────────────────────────────

        [Theory]
        [InlineData("Apple", "りんご")]
        [InlineData("apple", "りんご")]  // 大文字小文字は区別しない
        [InlineData("Grape", "Grape")]   // Display 属性なしは値そのもの
        [InlineData("Peach", "")]        // 未定義の値は空文字
        public void GetEnumDisplay_ReturnsExpected(string value, string expected)
        {
            Assert.Equal(expected, EnumUtility.GetEnumDisplay<Fruit>(value));
        }

        [Theory]
        [InlineData("Apple", "A01")]
        [InlineData("Orange", "")]
        [InlineData("Peach", "")]
        public void GetEnumSubValue_ReturnsExpected(string value, string expected)
        {
            Assert.Equal(expected, EnumUtility.GetEnumSubValue<Fruit>(value));
        }

        [Theory]
        [InlineData("Apple", 3)]
        [InlineData("Banana", 1)]
        [InlineData("Grape", 0)]
        [InlineData("Peach", 0)]
        public void GetEnumDisplayOrder_ReturnsExpected(string value, int expected)
        {
            Assert.Equal(expected, EnumUtility.GetEnumDisplayOrder<Fruit>(value));
        }

        [Theory]
        [InlineData("Apple", "赤い果物")]
        [InlineData("Banana", "Banana")] // Description なしは Enum 名
        [InlineData("Peach", "")]
        public void GetEnumDescription_ReturnsExpected(string value, string expected)
        {
            Assert.Equal(expected, EnumUtility.GetEnumDescription<Fruit>(value));
        }

        [Fact]
        public void GetDescription_ByTypeAndName_ReturnsDescriptionOrName()
        {
            Assert.Equal("赤い果物", EnumUtility.GetDescription(typeof(Fruit), nameof(Fruit.Apple)));
            Assert.Equal("Orange", EnumUtility.GetDescription(typeof(Fruit), nameof(Fruit.Orange)));
        }

        // ─── SelectListUtility ────────────────────────────────────────────────

        [Fact]
        public void GetEnumSelectListItem_AllValues_UsesNameAsValueAndDisplayAsText()
        {
            var items = SelectListUtility.GetEnumSelectListItem<Fruit>().ToList();

            Assert.Equal(new[] { "Apple", "Banana", "Orange", "Grape" }, items.Select(x => x.Value));
            Assert.Equal(new[] { "りんご", "バナナ", "みかん", "Grape" }, items.Select(x => x.Text));
        }

        [Fact]
        public void GetEnumSelectListItem_WithFilter_ReturnsOnlyListedInDefinitionOrder()
        {
            var items = SelectListUtility.GetEnumSelectListItem(new List<Fruit> { Fruit.Orange, Fruit.Apple }).ToList();

            // ポイント: 引数の並び順ではなく Enum の定義順で返す
            Assert.Equal(new[] { "Apple", "Orange" }, items.Select(x => x.Value));
        }

        [Fact]
        public void GetEnumSelectListItemToSubValue_UsesSubValueAsValue()
        {
            var items = SelectListUtility.GetEnumSelectListItemToSubValue<Fruit>().ToList();

            Assert.Equal(new[] { "A01", "B01", "", "" }, items.Select(x => x.Value));
        }

        [Fact]
        public void GetEnumSelectListItemOrder_SortsByDisplayOrder()
        {
            var items = SelectListUtility.GetEnumSelectListItemOrder<Fruit>().ToList();

            // Order 未指定（0）の Grape が先頭、以降 Order 昇順
            Assert.Equal(new[] { "Grape", "Banana", "Orange", "Apple" }, items.Select(x => x.Value));
        }

        [Fact]
        public void GetNumberSelectList_WithStep_IncludesUpperBound()
        {
            var items = SelectListUtility.GetNumberSelectList(1, 10, 3).ToList();

            Assert.Equal(new[] { "1", "4", "7", "10" }, items.Select(x => x.Value));
        }

        [Fact]
        public void GetNumberSelectList_WithFormat_FormatsValueAndText()
        {
            var items = SelectListUtility.GetNumberSelectList(0, 2, format: "00").ToList();

            Assert.Equal(new[] { "00", "01", "02" }, items.Select(x => x.Value));
            Assert.Equal(new[] { "00", "01", "02" }, items.Select(x => x.Text));
        }

        [Fact]
        public void GetNumberSelectList_StartGreaterThanMax_ReturnsEmpty()
        {
            Assert.Empty(SelectListUtility.GetNumberSelectList(5, 1));
        }
    }
}
