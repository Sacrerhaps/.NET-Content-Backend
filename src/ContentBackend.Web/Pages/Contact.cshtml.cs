using System.ComponentModel.DataAnnotations;
using ContentBackend.Web.Data;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages;

[EnableRateLimiting("form")]
public sealed class ContactModel(ApplicationDbContext db, IEmailSender email, ILogger<ContactModel> logger, ContentLocalizer loc) : PageModel
{
    public enum Sent
    {
        None,
        Contact,
        Quote,
    }

    // The automatic replies go to whatever address was typed into the form, from the site's
    // own mailbox. Echoing the visitor's name would make them a relay for text chosen by a
    // stranger ("Hello <link to a scam>,") to any inbox, so the body is fixed: nothing a
    // visitor submits reaches a third party.
    private const string ContactAutoReply =
        "Hello,\n\nThank you for writing to us. We have received your message and will answer as soon as we can.\n\nKind regards";

    private const string QuoteAutoReply =
        "Hello,\n\nThank you for your interest. We have received your request and will be in touch soon.\n\nKind regards";

    // Generous ceilings for real people that still stop a bot from pushing megabytes into
    // the inbox table and the notification mail. 254 is the longest valid e-mail address.
    private const string TooLong = "At most {1} characters.";

    [BindProperty]
    public ContactForm Contact { get; set; } = new();

    [BindProperty]
    public QuoteForm Quote { get; set; } = new();

    /// <summary>
    /// Which form was just accepted, for the thank-you line. It travels in TempData because
    /// the post redirects: returning the page would let a refresh resubmit the form, write a
    /// second message to the inbox and send the visitor a second automatic reply.
    /// </summary>
    [TempData]
    public string? SentKind { get; set; }

    public Sent Result => SentKind switch
    {
        nameof(Sent.Contact) => Sent.Contact,
        nameof(Sent.Quote) => Sent.Quote,
        _ => Sent.None,
    };

    /// <summary>
    /// A product page links here with ?product={slug}: the quote form then names that product,
    /// in the visitor's language.
    /// </summary>
    public async Task OnGetAsync(string? product, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(product) || product.Length > 120)
        {
            return;
        }

        var found = await db.Products.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == product && p.IsPublished, cancellationToken);
        if (found is not null)
        {
            Quote.Product = loc.T(ContentTypes.Product, found.Id, "Name", found.Name);
        }
    }

    public async Task<IActionResult> OnPostContactAsync(CancellationToken cancellationToken)
    {
        // Honeypot: a filled hidden field means a bot; accept quietly, do nothing.
        if (!string.IsNullOrEmpty(Contact.Website))
        {
            return Accepted(Sent.Contact);
        }

        // A textarea counts a line break as one character against maxlength but submits it
        // as CRLF, so a message the browser accepted could fail the server's limit by its
        // line count. Count (and store) line breaks the way the browser does.
        Contact.Message = Contact.Message?.Replace("\r\n", "\n", StringComparison.Ordinal);

        // The page carries two independent forms, so validate only the one that was
        // submitted rather than the whole (partly empty) model.
        ModelState.Clear();
        if (!TryValidateModel(Contact, nameof(Contact)))
        {
            return Page();
        }

        var submission = new FormSubmission
        {
            Kind = "contact",
            Name = Contact.Name,
            Email = Contact.Email,
            Phone = Contact.Phone,
            Message = Contact.Message,
        };

        // Save first so the message is never lost; the email is best-effort.
        db.FormSubmissions.Add(submission);
        await db.SaveChangesAsync(cancellationToken);

        var body = $"Name: {Contact.Name}\nEmail: {Contact.Email}\nPhone: {Contact.Phone}\n\n{Contact.Message}";
        await TrySendAsync($"New contact message from {Contact.Name}", body, cancellationToken);
        await TrySendToAsync(Contact.Email!, "We received your message", ContactAutoReply, cancellationToken);

        return Accepted(Sent.Contact);
    }

    public async Task<IActionResult> OnPostQuoteAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(Quote.Website))
        {
            return Accepted(Sent.Quote);
        }

        Quote.Message = Quote.Message?.Replace("\r\n", "\n", StringComparison.Ordinal);

        ModelState.Clear();
        if (!TryValidateModel(Quote, nameof(Quote)))
        {
            return Page();
        }

        // The product rides at the top of the message, so the inbox, the panel and the
        // notification show it without a schema change.
        var message = Quote.Message;
        if (!string.IsNullOrWhiteSpace(Quote.Product))
        {
            var line = $"Product: {Quote.Product.Trim()}";
            message = string.IsNullOrWhiteSpace(message) ? line : line + "\n\n" + message;
        }

        var submission = new FormSubmission
        {
            Kind = "quote",
            Company = Quote.Company,
            Name = Quote.Name,
            Email = Quote.Email,
            Location = Quote.Location,
            Message = message,
        };

        db.FormSubmissions.Add(submission);
        await db.SaveChangesAsync(cancellationToken);

        var body = $"Company: {Quote.Company}\nName: {Quote.Name}\nEmail: {Quote.Email}\nLocation: {Quote.Location}\n\n{message}";
        await TrySendAsync($"Quote request from {Quote.Company}", body, cancellationToken);
        await TrySendToAsync(Quote.Email!, "We received your request", QuoteAutoReply, cancellationToken);

        return Accepted(Sent.Quote);
    }

    private async Task TrySendAsync(string subject, string body, CancellationToken cancellationToken)
    {
        try
        {
            await email.SendAsync(subject, body, cancellationToken);
        }
        catch (Exception ex)
        {
            // The submission is already saved; a failed notification must not error the visitor.
            logger.LogWarning(ex, "Form notification email failed to send.");
        }
    }

    private async Task TrySendToAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        try
        {
            await email.SendToAsync(to, subject, body, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Auto-reply email failed to send.");
        }
    }

    private RedirectToPageResult Accepted(Sent kind)
    {
        SentKind = kind.ToString();
        return RedirectToPage();
    }

    public sealed class ContactForm
    {
        [Required(ErrorMessage = "Enter your name.")]
        [StringLength(100, ErrorMessage = TooLong)]
        [Display(Name = "Name")]
        public string? Name { get; set; }

        [Required(ErrorMessage = "Enter your email address.")]
        [StringLength(254, ErrorMessage = TooLong)]
        [EmailAddress(ErrorMessage = "The email address is not valid.")]
        [Display(Name = "Email")]
        public string? Email { get; set; }

        [StringLength(40, ErrorMessage = TooLong)]
        [Display(Name = "Phone")]
        public string? Phone { get; set; }

        [Required(ErrorMessage = "Tell us briefly what you need.")]
        [StringLength(5000, ErrorMessage = TooLong)]
        [Display(Name = "Message")]
        public string? Message { get; set; }

        // Honeypot, must stay empty.
        public string? Website { get; set; }
    }

    public sealed class QuoteForm
    {
        [Required(ErrorMessage = "Enter your company.")]
        [StringLength(150, ErrorMessage = TooLong)]
        [Display(Name = "Company")]
        public string? Company { get; set; }

        [Required(ErrorMessage = "Enter your name.")]
        [StringLength(100, ErrorMessage = TooLong)]
        [Display(Name = "Name")]
        public string? Name { get; set; }

        [Required(ErrorMessage = "Enter your email address.")]
        [StringLength(254, ErrorMessage = TooLong)]
        [EmailAddress(ErrorMessage = "The email address is not valid.")]
        [Display(Name = "Email")]
        public string? Email { get; set; }

        [StringLength(150, ErrorMessage = TooLong)]
        [Display(Name = "City / Country")]
        public string? Location { get; set; }

        [StringLength(5000, ErrorMessage = TooLong)]
        [Display(Name = "Message")]
        public string? Message { get; set; }

        /// <summary>Filled in from the product page the visitor came from; editable.</summary>
        [StringLength(150, ErrorMessage = TooLong)]
        [Display(Name = "Product")]
        public string? Product { get; set; }

        // Honeypot, must stay empty.
        public string? Website { get; set; }
    }
}
