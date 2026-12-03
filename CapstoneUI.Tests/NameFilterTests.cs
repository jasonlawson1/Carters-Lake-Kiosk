using Capstone_UI.Services;

namespace CapstoneUI.Tests;

// These tests use made-up stand-in words ("badword", "rat") so no real bad words live in the test code.
// The real list is BlockedWords.txt; the logic is the same no matter which words are in it.
[TestClass]
public sealed class NameFilterTests
{
    private readonly NameFilter _filter = new(
        blockedWords: new[] { "badword", "rat" },
        allowedNames: new[] { "Badwordsworth" });

    // ---------- Normal names ----------

    [TestMethod]
    public void NormalName_IsAllowed()
    {
        Assert.IsTrue(_filter.IsAllowed("Jay"));
    }

    [TestMethod]
    public void NameWithNumbers_IsAllowed()
    {
        Assert.IsTrue(_filter.IsAllowed("Sam123"));
    }

    // ---------- Long blocked words: caught anywhere ----------

    [TestMethod]
    public void BlockedWord_IsBlocked()
    {
        Assert.IsFalse(_filter.IsAllowed("badword"));
    }

    [TestMethod]
    public void BlockedWord_DifferentCase_IsBlocked()
    {
        Assert.IsFalse(_filter.IsAllowed("BaDwOrD"));
    }

    [TestMethod]
    public void BlockedWord_HiddenInsideName_IsBlocked()
    {
        Assert.IsFalse(_filter.IsAllowed("xXbadwordXx"));
    }

    [TestMethod]
    public void BlockedWord_WithNumberSwaps_IsBlocked()
    {
        Assert.IsFalse(_filter.IsAllowed("b4dw0rd"));
    }

    [TestMethod]
    public void BlockedWord_SplitWithDotsOrSpaces_IsBlocked()
    {
        Assert.IsFalse(_filter.IsAllowed("b.a.d.w.o.r.d"));
        Assert.IsFalse(_filter.IsAllowed("bad word"));
    }

    // ---------- Short blocked words: only as a whole word ----------

    [TestMethod]
    public void ShortBlockedWord_OnItsOwn_IsBlocked()
    {
        Assert.IsFalse(_filter.IsAllowed("Rat"));
        Assert.IsFalse(_filter.IsAllowed("R@T"));
    }

    [TestMethod]
    public void ShortBlockedWord_AsSeparateWord_IsBlocked()
    {
        Assert.IsFalse(_filter.IsAllowed("Rat King"));
    }

    [TestMethod]
    public void ShortBlockedWord_InsideARealWord_IsAllowed()
    {
        // The Scunthorpe problem: short words show up inside lots of innocent names
        Assert.IsTrue(_filter.IsAllowed("Pirate"));
        Assert.IsTrue(_filter.IsAllowed("Socrates"));
    }

    // ---------- Allow list ----------

    [TestMethod]
    public void AllowedName_IsAllowed_EvenThoughItContainsABlockedWord()
    {
        Assert.IsTrue(_filter.IsAllowed("Badwordsworth"));
    }

    [TestMethod]
    public void AllowedName_WithFirstName_IsAllowed()
    {
        Assert.IsTrue(_filter.IsAllowed("Sam Badwordsworth"));
    }

    [TestMethod]
    public void SimilarNameNotOnAllowList_IsBlocked()
    {
        Assert.IsFalse(_filter.IsAllowed("Badwordsmith"));
    }

    [TestMethod]
    public void AllowedName_DoesNotHideABlockedWordNextToIt()
    {
        Assert.IsFalse(_filter.IsAllowed("Badwordsworth badword"));
    }

    // ---------- Empty lists ----------

    [TestMethod]
    public void EmptyBlockList_AllowsEverything()
    {
        var noWords = new NameFilter(Array.Empty<string>());

        Assert.IsTrue(noWords.IsAllowed("badword"));
    }
}