namespace OnTheAccount.Game;

public abstract partial class CareerSheet
{
    protected void Coach(string topic, string text)
    {
        var key = $"shore-{topic}";
        if (!Options.Now.Teaching || Options.Now.Learnt.Contains(key)) return;
        Write(text, 16, Ui.Faded);
        Choice("Dismiss this lesson", () =>
        {
            Stage.Learn(key);
            Refresh();
        });
    }
}
