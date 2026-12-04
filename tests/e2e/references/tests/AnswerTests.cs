static class AnswerTests
{
    [Test]
    static void Answers()
    {
        if (App.Answer() != 42) throw Panic("wrong answer"u8);
    }
}
