using System.Windows;
using System.Windows.Input;

namespace Parry;

public partial class TestWindow : Window
{
    public TestWindow()
    {
        InitializeComponent();
        WindowIcon.Apply(this);
        Sample.Text =
            "Parry 最小实验版。\n" +
            "一个极简且优雅的Windows版PopClip\n\n" +
            "拖拽选中这段文字，或双击某个词，附近应出现一条不抢焦点的工具条。\n\n" +
            "复制 / 剪切 / 粘贴：可编辑文本里可用。\n" +
            "记事本：把选区写成临时文件并用记事本打开。\n" +
            "搜索：Google。\n" +
            "词典：设置里可选欧路或有道网页。\n" +
            "NextAI Translator：本机 App 开着时会弹出它的翻译窗。\n" +
            "朗读：用系统语音读出选区。\n" +
            "这是一句用来测试中文朗读的话。\n" +
            "This sentence is for testing English speech.\n" +
            "链接：只在选中网址时出现。测试：https://learn.microsoft.com/windows";
        Sample.CaretIndex = 0;
    }

    private void OnSampleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount < 3)
            return;

        var index = Sample.GetCharacterIndexFromPoint(e.GetPosition(Sample), true);
        var text = Sample.Text ?? "";
        if (text.Length == 0)
            return;

        index = Math.Clamp(index, 0, text.Length);
        var start = index;
        while (start > 0 && text[start - 1] != '\n')
            start--;
        var end = index;
        while (end < text.Length && text[end] != '\n')
            end++;

        Sample.Select(start, Math.Max(0, end - start));
        e.Handled = true;
    }
}
