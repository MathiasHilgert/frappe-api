namespace Frappe.Platform.Domain.Tests;

/// <summary>
/// Where a joiner or a non-joiner is seen, by the rules of Unicode: Joining_Type for the scripts that are written
/// joined, Indic_Syllabic_Category and the virama (Canonical_Combining_Class 9) for those of India, and ZWJ sequences
/// for emojis.
/// </summary>
public sealed class JoinerContextTests
{
    [Test]
    // Persian mi- prefix. RFC 5892 A.1 (Joining_Type), UTS 39 A1
    [Arguments("می\u200Cخواهم")]
    // Persian plural. RFC 5892 A.1 (Joining_Type), UTS 39 A1
    [Arguments("کتاب\u200Cها")]
    // Persian, after silent heh. RFC 5892 A.1 (Joining_Type), UTS 39 A1
    [Arguments("خانه\u200Cها")]
    // Persian, UTS 39 figure 1. RFC 5892 A.1 (Joining_Type), UTS 39 A1
    [Arguments("نامه\u200Cای")]
    // mark (Jt=T) between letter and ZWNJ. RFC 5892 A.1 (Joining_Type), UTS 39 A1
    [Arguments("مَ\u200Cن")]
    // Urdu compound. RFC 5892 A.1 (Joining_Type), UTS 39 A1
    [Arguments("خوب\u200Cصورت")]
    // Sorani Hewler, old spelling of ae. RFC 5892 A.1 (Joining_Type), UTS 39 A1
    [Arguments("هه\u200Cولێر")]
    // Sorani, old spelling of ae before a right-joining letter. RFC 5892 A.1 (Joining_Type), UTS 39 A1
    [Arguments("ده\u200Cرگا")]
    // heh of the Hijri year, initial form at the end. Joining_Type=D before and nothing that joins after; not in A.2
    [Arguments("ه\u200D")]
    // Hijri solar year abbreviation. Joining_Type=D before and nothing that joins after; not in A.2
    [Arguments("ه\u200D. ش")]
    // ZWNJ between a letter and the tatweel, which would be joined. After: Jt=Join_Causing
    [Arguments("م\u200Cـحمد")]
    // Hindi half form. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("क्\u200Dष")]
    // Hindi explicit halant. UTS 39 A2, also RFC 5892 A.1 (after Virama, before a letter)
    [Arguments("क्\u200Cष")]
    // Marathi eyelash ra. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("दर्\u200Dया")]
    // Marathi/Hindi loan: halant kept. UTS 39 A2, also RFC 5892 A.1 (after Virama, before a letter)
    [Arguments("पुणेकर्\u200Cस")]
    // Bengali RAB, ya-phalaa after ra. UTS 39 3.1.1, item 2: letter ZWJ Virama letter; not in A.2
    [Arguments("র\u200D্যাব")]
    // Bengali explicit hasanta. UTS 39 A2, also RFC 5892 A.1 (after Virama, before a letter)
    [Arguments("উদ্\u200Cযাপন")]
    // Bengali half form. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("ক্\u200Dষ")]
    // Bengali khanda ta, legacy, at the end. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("হঠাত্\u200D")]
    // Malayalam chillu n, legacy, at the end. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("അവന്\u200D")]
    // Malayalam chillu rr, legacy, inside. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("അവര്\u200Dക്ക്")]
    // Malayalam eyewitness, UTS 39 figure 2. UTS 39 A2, also RFC 5892 A.1 (after Virama, before a letter). By rule: not
    // seen in Noto
    [Arguments("ദൃക്\u200Cസാക്ഷി")]
    // Malayalam Tamil Nadu. UTS 39 A2, also RFC 5892 A.1 (after Virama, before a letter). By rule: not seen in Noto
    [Arguments("തമിഴ്\u200Cനാട്")]
    // Malayalam explicit chandrakkala. UTS 39 A2, also RFC 5892 A.1 (after Virama, before a letter)
    [Arguments("ക്\u200Cഷ")]
    // Sinhala Sri Lanka, rakaaraansaya. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("ශ්\u200Dරී ලංකා")]
    // Sinhala repaya. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("ධර්\u200Dම")]
    // Sinhala yansaya. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("වාක්\u200Dය")]
    // Sinhala conjunct. RFC 5892 A.2, UTS 39 B (after Virama)
    [Arguments("ක්\u200Dෂ")]
    // Sinhala touching letters. UTS 39 3.1.1, item 2: letter ZWJ Virama letter; not in A.2
    [Arguments("ක\u200D්ව")]
    // Kannada rank, ra without reph. UTS 39 3.1.1, item 2: letter ZWJ Virama letter; not in A.2
    [Arguments("ರ\u200D್ಯಾಂಕ್")]
    // Tamil, no kssa conjunct. UTS 39 A2, also RFC 5892 A.1 (after Virama, before a letter)
    [Arguments("க்\u200Cஷ")]
    public async Task JoinerThatWritesALanguage_IsPlain(string text) =>
        await Assert.That(WrittenText.IsPlain(text)).IsTrue();

    /// <summary>UTS 51, ED-16: an emoji ZWJ sequence. RFC 5892 A.2 takes none of them.</summary>
    [Test]
    [Arguments("👩\u200D🍳")]
    [Arguments("🏳\uFE0F\u200D🌈")]
    [Arguments("👩🏽\u200D🚀")]
    [Arguments("🤦\u200D♂\uFE0F")]
    [Arguments("🙂\u200D↔\uFE0F")]
    [Arguments("👨\u200D👩\u200D👧\u200D👦")]
    [Arguments("❤\uFE0F\u200D🔥")]
    [Arguments("👁\uFE0F\u200D🗨\uFE0F")]
    [Arguments("🐈\u200D⬛")]
    public async Task JoinerOfAnEmoji_IsPlain(string text) => await Assert.That(WrittenText.IsPlain(text)).IsTrue();

    /// <summary>With it and without it, the glyphs are the same.</summary>
    [Test]
    // ZWNJ after a right-joining letter. Before: Jt=Right_Joining, InSC=Other; after: Jt=Dual_Joining
    [Arguments("در\u200Cس")]
    // ZWNJ after a right-joining letter, as many write it. Before: Jt=Right_Joining, InSC=Other; after: Jt=Dual_Joining
    [Arguments("کار\u200Cها")]
    // Urdu, ZWNJ after yeh barree (Jt=R). Before: Jt=Right_Joining, InSC=Other; after: Jt=Dual_Joining
    [Arguments("بے\u200Cخبر")]
    // ZWNJ at the end after Jt=R. Before: Jt=Right_Joining, InSC=Other; after: nothing
    [Arguments("در\u200C")]
    // ZWNJ at the end after Jt=D. Before: Jt=Dual_Joining, InSC=Other; after: nothing
    [Arguments("می\u200C")]
    // ZWNJ before a blank. Before: Jt=Dual_Joining, InSC=Other; after: Jt=Non_Joining
    [Arguments("می\u200C خواهم")]
    // Sorani old ae at the end. Before: Jt=Dual_Joining, InSC=Other; after: nothing
    [Arguments("ئێمه\u200C")]
    // ZWJ between two that join already. Before: Jt=Dual_Joining, InSC=Other; after: Jt=Dual_Joining
    [Arguments("س\u200Dلام")]
    // the same, with a mark between. Before: Jt=Transparent, InSC=Other; after: Jt=Dual_Joining
    [Arguments("سَ\u200Dلام")]
    // ZWJ at the end after Jt=R. Before: Jt=Right_Joining, InSC=Other; after: nothing
    [Arguments("در\u200D")]
    // ZWNJ after Jt=U. Before: Jt=Non_Joining, InSC=Other; after: Jt=Right_Joining
    [Arguments("ء\u200Cا")]
    // ZWNJ between digits. Before: Jt=Non_Joining, InSC=Other; after: Jt=Non_Joining
    [Arguments("۱\u200C۲")]
    // ZWJ between digits. Before: Jt=Non_Joining, InSC=Other; after: Jt=Non_Joining
    [Arguments("۱\u200D۲")]
    // ZWNJ before Jt=U. Before: Jt=Dual_Joining, InSC=Other; after: Jt=Non_Joining
    [Arguments("س\u200Cء")]
    // ZWJ with no virama. Before: Jt=Non_Joining, InSC=Consonant; after: Jt=Non_Joining
    [Arguments("क\u200Dष")]
    // ZWNJ with no virama. Before: Jt=Non_Joining, InSC=Consonant; after: Jt=Non_Joining
    [Arguments("क\u200Cष")]
    // ZWJ after a vowel sign, at the end. Before: Jt=Non_Joining, InSC=Vowel_Dependent; after: nothing
    [Arguments("श्री\u200D")]
    // ZWNJ after a vowel sign. Before: Jt=Non_Joining, InSC=Vowel_Dependent; after: Jt=Non_Joining
    [Arguments("श्री\u200Cमान")]
    // ZWNJ after a vowel. Before: Jt=Non_Joining, InSC=Vowel_Independent; after: Jt=Non_Joining
    [Arguments("अ\u200Cब")]
    // ZWJ between digits. Before: Jt=Non_Joining, InSC=Number; after: Jt=Non_Joining
    [Arguments("१\u200D२")]
    // ZWNJ after a virama at the end. A.1 takes it; UTS 39 A2 does not: no letter comes next
    [Arguments("पश्चात्\u200C")]
    // ZWNJ after a virama before a blank. A.1 takes it; UTS 39 A2 does not: no letter comes next
    [Arguments("पश्चात्\u200C है")]
    // ZWNJ with no virama. Before: Jt=Non_Joining, InSC=Consonant; after: Jt=Non_Joining
    [Arguments("ক\u200Cষ")]
    // ZWJ with no virama. Before: Jt=Non_Joining, InSC=Consonant; after: nothing
    [Arguments("ന\u200D")]
    // ZWNJ after a chandrakkala at the end. A.1 takes it; UTS 39 A2 does not: no letter comes next
    [Arguments("അത്\u200C")]
    // ZWJ after the tatweel, that joins already
    [Arguments("محمـ\u200D")]
    [Arguments("محمـ\u200D علي")]
    // ZWJ before the tatweel, that joins already. After: Jt=Join_Causing
    [Arguments("م\u200Dـحمد")]
    // a virama on, or before, a letter of another script
    [Arguments("क्\u200Cabc")]
    [Arguments("A\u094D\u200Dष")]
    // U+FE0F on a letter makes no emoji of it
    [Arguments("A\uFE0F\u200D🍳")]
    public async Task JoinerThatChangesNothing_IsNotPlain(string text) =>
        await Assert.That(WrittenText.IsPlain(text)).IsFalse();
}
