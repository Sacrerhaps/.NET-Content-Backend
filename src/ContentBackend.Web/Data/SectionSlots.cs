namespace ContentBackend.Web.Data;

/// <summary>What kind of value a slot holds.</summary>
public enum SlotKind
{
    /// <summary>A path to an image, the same in every language.</summary>
    Image,

    /// <summary>A short line: a heading, an eyebrow, a button label.</summary>
    Text,

    /// <summary>Several sentences. Rendered as a taller box in the admin panel.</summary>
    Paragraph,

    /// <summary>"1" or "0", the same in every language: a section the editor can switch off
    /// and back on without losing its pictures and words.</summary>
    Toggle,
}

/// <summary>
/// One editable hole in a fixed page.
///
/// <paramref name="Default"/> is what the page was written with, in the default language
/// (English), so a slot with no row behaves exactly as written. For an image it is the
/// path. <paramref name="Translations"/> carries the wording compiled in for other
/// languages, keyed by culture code.
/// </summary>
public sealed record SectionSlot(
    string Key,
    SlotKind Kind,
    string Label,
    string Default,
    string? Hint = null,
    IReadOnlyDictionary<string, string>? Translations = null)
{
    public bool IsText => Kind is SlotKind.Text or SlotKind.Paragraph;

    /// <summary>The wording written in code for exactly this culture, or null. Never the
    /// default-language text.</summary>
    public string? TranslationFor(string culture) =>
        Translations is not null
        && Translations.TryGetValue(culture, out var value)
        && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;

    /// <summary>The compiled wording for a culture, falling back to the default language.</summary>
    public string DefaultFor(string culture) => TranslationFor(culture) ?? Default;
}

/// <summary>A fixed page and the slots it offers.</summary>
public sealed record SectionPage(string Key, string Title, string Url, IReadOnlyList<SectionSlot> Slots);

/// <summary>
/// The slots a page offers, declared in code.
///
/// This is the whole of the "the structure is fixed, the content is not" rule. An editor
/// picks a different photograph or rewords a heading for a slot that already exists; they
/// cannot add a section, remove one, or change the order, because a section is not data
/// anywhere in this system. Adding a slot is a code change, which is the point: the design
/// stays reviewable.
///
/// Every default here is the literal text or path that sits in the Razor file, so the table
/// starts empty and the site looks identical until someone changes something.
/// </summary>
public static class SectionSlots
{
    /// <summary>The slot group for words every page shares (menu, footer, buttons); not a page.</summary>
    public const string SharedKey = "shared";

    private const string ImageHint = "Recommended size: 2400 x 1600 px, landscape (3:2). Shown full width on a desktop; cropped from the middle on a phone, so keep the subject centred.";

    private static SectionSlot Text(string key, string label, string en, string es, string tr, string? hint = null) =>
        new(key, SlotKind.Text, label, en, hint, new Dictionary<string, string> { ["es"] = es, ["tr"] = tr });

    private static SectionSlot Paragraph(string key, string label, string en, string es, string tr, string? hint = null) =>
        new(key, SlotKind.Paragraph, label, en, hint, new Dictionary<string, string> { ["es"] = es, ["tr"] = tr });

    private static SectionSlot Image(string key, string label, string path, string? hint = null) =>
        new(key, SlotKind.Image, label, path, hint);

    public static readonly IReadOnlyList<SectionPage> Pages =
    [
        new(SharedKey, "Shared texts", "/",
        [
            Text("nav.home", "Menu: home", "Home", "Inicio", "Ana sayfa"),
            Text("nav.products", "Menu: products", "Products", "Productos", "Ürünler"),
            Text("nav.about", "Menu: about", "About", "Nosotros", "Hakkımızda"),
            Text("nav.contact", "Menu: contact", "Contact", "Contacto", "İletişim"),
            Text("compare.before", "Comparison: before label", "Before", "Antes", "Önce"),
            Text("compare.after", "Comparison: after label", "After", "Después", "Sonra"),
            Text("footer.pages", "Footer: pages heading", "Pages", "Páginas", "Sayfalar"),
            Text("footer.note", "Footer: note", "A fictional ceramics studio used as demo content.", "Un estudio de cerámica ficticio usado como contenido de ejemplo.", "Örnek içerik olarak kullanılan kurgusal bir seramik atölyesi."),
        ]),

        new("home", "Home", "/",
        [
            Paragraph("seo.description", "SEO description", "Hand-made ceramics from a small studio: tableware, vases and custom orders.",
                "Cerámica hecha a mano en un estudio pequeño: vajilla, jarrones y encargos.",
                "Küçük bir atölyeden el yapımı seramik: sofra takımları, vazolar ve özel siparişler."),
            Image("hero.image", "Hero: image", "/img/hero.png", ImageHint),
            Text("hero.eyebrow", "Hero: eyebrow", "Ceramics studio", "Estudio de cerámica", "Seramik atölyesi"),
            Text("hero.title", "Hero: title", "Made by hand, one piece at a time", "Hecho a mano, pieza a pieza", "Elde, parça parça yapıldı"),
            Paragraph("hero.lead", "Hero: lead", "Tableware, vases and small runs made in the studio and finished in a wood-fired kiln.",
                "Vajilla, jarrones y pequeñas series hechas en el estudio y cocidas en horno de leña.",
                "Atölyede üretilen ve odun ateşinde pişirilen sofra takımları, vazolar ve küçük seriler."),
            Text("hero.cta", "Hero: button", "See the products", "Ver los productos", "Ürünleri gör"),
            new("featured.show", SlotKind.Toggle, "Featured products section", "1",
                "Shows or hides the row of products under the hero. The pictures and words are kept while it is off."),
            Text("featured.title", "Featured: title", "From the studio", "Del estudio", "Atölyeden"),
            Paragraph("intro.body", "Intro: text", "Every piece is thrown, trimmed and glazed by one of two potters. Nothing is cast, and no two pieces match exactly.",
                "Cada pieza se tornea, se retoca y se esmalta a mano por una de dos ceramistas. Nada se fabrica en molde y no hay dos piezas iguales.",
                "Her parça iki seramik ustasından biri tarafından çevrilir, rötuşlanır ve sırlanır. Hiçbir şey kalıpla dökülmez, iki parça da birebir aynı olmaz."),
        ]),

        new("about", "About", "/about",
        [
            Text("hero.title", "Header: title", "About the studio", "Sobre el estudio", "Atölye hakkında"),
            Paragraph("hero.lead", "Header: lead", "A small workshop with a shared kiln and a long waiting list.",
                "Un taller pequeño con un horno compartido y una lista de espera larga.",
                "Ortak bir fırını ve uzun bir bekleme listesi olan küçük bir atölye."),
            Image("cover.image", "Cover image", "/img/about.png", "Recommended size: 2400 x 1260 px, landscape (about 2:1)."),
            Paragraph("body", "Body text", "The studio opened as a rented corner of a shared workshop and grew from there.\nWe fire twice a month. Orders placed between firings wait for the next one.",
                "El estudio empezó como un rincón alquilado en un taller compartido y creció desde allí.\nCocemos dos veces al mes. Los pedidos entre cocciones esperan a la siguiente.",
                "Atölye, ortak bir atölyede kiralanan bir köşede başladı ve oradan büyüdü.\nAyda iki kez pişiriyoruz. Pişirimler arasında verilen siparişler bir sonrakini bekler."),
        ]),

        new("products", "Products", "/products",
        [
            Paragraph("seo.description", "SEO description", "Tableware, vases and custom orders from the studio.",
                "Vajilla, jarrones y encargos del estudio.",
                "Atölyeden sofra takımları, vazolar ve özel siparişler."),
            Text("hero.eyebrow", "Header: eyebrow", "Range", "Gama", "Koleksiyon"),
            Text("hero.title", "Header: title", "Products", "Productos", "Ürünler"),
            Paragraph("hero.lead", "Header: lead", "A short range, made in small runs. Ask about custom sizes.",
                "Una gama corta, hecha en series pequeñas. Pregunte por medidas a pedido.",
                "Küçük serilerle üretilen kısa bir koleksiyon. Özel ölçüler için sorun."),
        ]),

        new("contact", "Contact", "/contact",
        [
            Text("hero.title", "Header: title", "Contact", "Contacto", "İletişim"),
            Paragraph("hero.lead", "Header: lead", "Write to us about an order, a visit or anything else.",
                "Escríbanos para un pedido, una visita o cualquier otra cosa.",
                "Sipariş, ziyaret ya da başka bir konuda bize yazın."),
            Text("form.contact.title", "Message form: title", "Send a message", "Enviar un mensaje", "Mesaj gönder"),
            Text("form.quote.title", "Quote form: title", "Ask for a quote", "Pedir un presupuesto", "Teklif iste"),
            Paragraph("form.thanks", "Thank-you line", "Thank you. We have your message and will answer soon.",
                "Gracias. Hemos recibido su mensaje y respondemos pronto.",
                "Teşekkürler. Mesajınızı aldık, yakında yanıtlayacağız."),
        ]),
    ];

    public static SectionPage? Find(string pageKey) =>
        Pages.FirstOrDefault(p => string.Equals(p.Key, pageKey, StringComparison.Ordinal));

    public static SectionSlot? FindSlot(string pageKey, string slotKey) =>
        Find(pageKey)?.Slots.FirstOrDefault(s => string.Equals(s.Key, slotKey, StringComparison.Ordinal));
}
