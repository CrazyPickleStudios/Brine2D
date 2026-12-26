using Brine2D.Events;
using Brine2D.Input;
using Microsoft.Extensions.Logging.Abstractions;

namespace Brine2D.Tests.Input;

public sealed class InputContextImeTests : IDisposable
{
    private readonly InputContext _context = new(
        NullLogger<InputContext>.Instance,
        new EventBus(),
        new EventBus());

    public void Dispose()
    {
        (_context as IDisposable)?.Dispose();
    }

    [Fact]
    public void ImeComposition_Initially_IsEmpty()
    {
        Assert.Equal(string.Empty, _context.ImeComposition);
        Assert.Equal(0, _context.ImeCompositionCursor);
    }

    [Fact]
    public void SetImeComposition_WhileTextInputIsInactive_IsIgnored()
    {
        _context.SetImeComposition("ni", 1);

        Assert.Equal(string.Empty, _context.ImeComposition);
        Assert.Equal(0, _context.ImeCompositionCursor);
    }

    [Fact]
    public void SetImeComposition_WhileActive_StoresTextAndCursor()
    {
        _context.StartTextInput();

        _context.SetImeComposition("abc", 2);

        Assert.Equal("abc", _context.ImeComposition);
        Assert.Equal(2, _context.ImeCompositionCursor);
    }

    [Fact]
    public void SetImeComposition_NegativeCursor_PlacesCaretAtTheEnd()
    {
        _context.StartTextInput();

        _context.SetImeComposition("abc", -1);

        Assert.Equal(3, _context.ImeCompositionCursor);
    }

    [Fact]
    public void SetImeComposition_CursorBeyondTheText_IsClampedToTheEnd()
    {
        _context.StartTextInput();

        _context.SetImeComposition("ab", 10);

        Assert.Equal(2, _context.ImeCompositionCursor);
    }

    [Fact]
    public void SetImeComposition_CursorCountsCharactersNotUtf16Units()
    {
        _context.StartTextInput();

        _context.SetImeComposition("\U0001F600a\U0001F600b", 2);

        Assert.Equal(3, _context.ImeCompositionCursor);
    }

    [Fact]
    public void SetImeComposition_EmptyText_ClearsTheComposition()
    {
        _context.StartTextInput();
        _context.SetImeComposition("abc", 1);

        _context.SetImeComposition(string.Empty, 0);

        Assert.Equal(string.Empty, _context.ImeComposition);
        Assert.Equal(0, _context.ImeCompositionCursor);
    }

    [Fact]
    public void StopTextInput_ClearsTheComposition()
    {
        _context.StartTextInput();
        _context.SetImeComposition("abc", 1);

        _context.StopTextInput();

        Assert.Equal(string.Empty, _context.ImeComposition);
        Assert.Equal(0, _context.ImeCompositionCursor);
    }

    [Fact]
    public void StartTextInput_AfterStop_BeginsWithoutAStaleComposition()
    {
        _context.StartTextInput();
        _context.SetImeComposition("abc", 1);
        _context.StopTextInput();

        _context.StartTextInput();

        Assert.Equal(string.Empty, _context.ImeComposition);
    }
}
