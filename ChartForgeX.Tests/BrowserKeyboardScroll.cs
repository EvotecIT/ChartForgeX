using Microsoft.Playwright;

namespace ChartForgeX.Tests;

/// <summary>Scrolls a focused region with a real arrow key.</summary>
internal static class BrowserKeyboardScroll {
    /// <summary>Holds the right arrow until the region has scrolled.</summary>
    /// <remarks>A busy WebKit can drop a key press or cancel the scroll animation it starts, and waiting never brings that press
    /// back. Each attempt is a real key press, so a region the keyboard can't scroll still fails.</remarks>
    internal static async Task RightAsync(IPage page, string selector) {
        for (var attempt = 1; ; attempt++) {
            await page.Keyboard.PressAsync("ArrowRight", new KeyboardPressOptions { Delay = 100 });
            try {
                await page.WaitForFunctionAsync("selector => document.querySelector(selector).scrollLeft > 0", selector, new() { Timeout = 3000 });
                return;
            } catch (TimeoutException) when (attempt < 5) { }
        }
    }
}
