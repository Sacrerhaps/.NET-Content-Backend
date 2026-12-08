using ContentBackend.Web.Infrastructure.Localization;

namespace ContentBackend.Web.Infrastructure;

/// <summary>The error page's wording for one culture and one kind of failure.</summary>
public sealed record ErrorCopy(
    string Title,
    string Heading,
    string Body,
    string HomeLabel,
    string ContactLabel);

/// <summary>
/// The error page's text in every shipped culture. This copy lives in code rather than in
/// the database on purpose: an error page may well be reporting that the database is
/// unreachable, so the one page that has to render when everything else fails cannot need
/// a query to do it. An unrecognised culture falls back to the default language, the same
/// rule <see cref="Services.ContentLocalizer"/> applies to content. The navigation labels
/// repeat between a culture's two entries so that each entry reads as one complete screen
/// for a native reviewer.
/// </summary>
public static class ErrorText
{
    /// <summary>
    /// The copy for <paramref name="culture"/>, in the "page is missing" wording when
    /// <paramref name="notFound"/> is set and the "something broke" wording otherwise.
    /// </summary>
    public static ErrorCopy For(string culture, bool notFound)
    {
        var sheet = Sheets.TryGetValue(culture, out var found)
            ? found
            : Sheets[SupportedCultures.Default];

        return notFound ? sheet.NotFound : sheet.Failure;
    }

    private sealed record Sheet(ErrorCopy NotFound, ErrorCopy Failure);

    private static readonly Dictionary<string, Sheet> Sheets = new(StringComparer.OrdinalIgnoreCase)
    {
        ["es"] = new Sheet(
            new ErrorCopy(
                "Página no encontrada",
                "Esta página no existe.",
                "Puede que el enlace haya cambiado o que la página ya no esté publicada. Vuelve al inicio o escríbenos y te ayudamos.",
                "Volver al inicio",
                "Contacto"),
            new ErrorCopy(
                "Algo salió mal",
                "Algo salió mal.",
                "Ha ocurrido un error inesperado. Vuelve a intentarlo en un momento; si sigue igual, escríbenos.",
                "Volver al inicio",
                "Contacto")),

        ["en"] = new Sheet(
            new ErrorCopy(
                "Page not found",
                "This page does not exist.",
                "The link may have changed, or the page is no longer published. Head back to the start, or write to us and we will point you the right way.",
                "Back to home",
                "Contact"),
            new ErrorCopy(
                "Something went wrong",
                "Something went wrong.",
                "An unexpected error occurred. Please try again in a moment; if it persists, write to us.",
                "Back to home",
                "Contact")),

        ["tr"] = new Sheet(
            new ErrorCopy(
                "Sayfa bulunamadı",
                "Bu sayfa yok.",
                "Bağlantı değişmiş ya da sayfa artık yayında olmayabilir. Ana sayfaya dönün ya da bize yazın, yardımcı oluruz.",
                "Ana sayfaya dön",
                "İletişim"),
            new ErrorCopy(
                "Bir şeyler ters gitti",
                "Bir şeyler ters gitti.",
                "Beklenmeyen bir hata oluştu. Birazdan tekrar deneyin; sürerse bize yazın.",
                "Ana sayfaya dön",
                "İletişim")),

        ["ar"] = new Sheet(
            new ErrorCopy(
                "الصفحة غير موجودة",
                "هذه الصفحة غير موجودة.",
                "ربما تغيّر الرابط، أو لم تعد الصفحة منشورة. عُد إلى الصفحة الرئيسية أو راسلنا وسنساعدك.",
                "العودة إلى الرئيسية",
                "تواصل معنا"),
            new ErrorCopy(
                "حدث خطأ ما",
                "حدث خطأ ما.",
                "وقع خطأ غير متوقع. أعد المحاولة بعد قليل، وإن تكرر الخطأ فراسلنا.",
                "العودة إلى الرئيسية",
                "تواصل معنا")),
    };
}
