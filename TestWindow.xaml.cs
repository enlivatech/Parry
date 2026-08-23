using System.Windows;

namespace Parry;

public partial class TestWindow : Window
{
    public TestWindow()
    {
        InitializeComponent();
        WindowIcon.Apply(this);
        Sample.Text =
            "Parry 最小实验版。\n\n" +
            "拖拽选中这段文字，或双击某个词，附近应出现一条不抢焦点的工具条。\n\n" +
            "复制 / 剪切 / 粘贴：可编辑文本里可用。\n" +
            "搜索：Google。词典：有欧路就打开欧路，否则打开有道网页。记事本：把选区另开一份。\n" +
            "链接：只在选中网址时出现。\n\n" +
            "elegant\n" +
            "https://learn.microsoft.com/windows";
        Sample.CaretIndex = 0;
    }
}
