namespace Toykhan.Tugra.Tests;

// The invented texts of a bookshop that the tests write and read back.
internal static class BookshopText
{
    // Lower case letters, spaces and a semicolon: the segmenter keeps this as one byte segment, so that a length is a number of bytes.
    private const string Sentence = "a reader at the corner bookshop orders the blue atlas and keeps it on the third shelf; ";

    // Turkish, Arabic and emoji; the short ones give a reader that guesses the encoding the least to go by.
    internal static readonly string[] Unicode =
    [
        "Çağlayan Kitabevi",
        "Şiir rafı",
        "İnce ığdır ÖZEL ÜRÜN: şöför, çiğ, Iğdır",
        "Sipariş notu: 3 kitap, ödeme kapıda; teslimat Çarşamba günü öğleden sonra.",
        "مكتبة الشلال",
        "حديقة الكتب الصغيرة: الطبعة الثانية، الرف 12",
        "📚",
        "Siparişiniz hazır 📚✨👩\U0000200D👩\U0000200D👧",
        "Gift note: enjoy the book 🎁",
    ];

    // As many characters of the sentence as asked for, from a place in it, so that texts of one length differ.
    internal static string OfLength(int length, int start = 0) =>
        string.Create(length, start, (characters, from) =>
        {
            for (var i = 0; i < characters.Length; i++)
            {
                characters[i] = Sentence[(from + i) % Sentence.Length];
            }
        });
}
