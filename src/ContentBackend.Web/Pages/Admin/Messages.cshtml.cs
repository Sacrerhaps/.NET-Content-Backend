using ContentBackend.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

public sealed class MessagesModel(ApplicationDbContext db) : PageModel
{
    /// <summary>How many words of a message the list shows before it has to be opened.</summary>
    public const int PreviewWordLimit = 100;

    public IReadOnlyList<FormSubmission> Items { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Items = await db.FormSubmissions
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Cuts a message down to <see cref="PreviewWordLimit"/> words for the list.
    /// The cut is an index back into the original text rather than a rebuilt string of
    /// words, because the visitor's own paragraph breaks have to survive into the preview,
    /// and it counts runs of whitespace as one separator so a message written with blank
    /// lines is not charged empty "words".
    /// </summary>
    public static (string Text, bool IsTruncated) BuildPreview(string? message)
    {
        var text = (message ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return (string.Empty, false);
        }

        var words = 0;
        var inWord = false;
        var cut = -1;

        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                if (inWord)
                {
                    inWord = false;
                    if (words == PreviewWordLimit)
                    {
                        cut = i;
                        break;
                    }
                }
            }
            else if (!inWord)
            {
                inWord = true;
                words++;
            }
        }

        // Nothing but trailing whitespace after the cut means the message really did end
        // there, so it must not be advertised as having more to read.
        if (cut < 0 || text.AsSpan(cut).IsWhiteSpace())
        {
            return (text, false);
        }

        return (text[..cut], true);
    }

    /// <summary>
    /// Builds the reply link for a submission.
    ///
    /// The address is escaped per part, not as a whole: RFC 6068 spells a mailto address as
    /// local-part "@" domain, so escaping the "@" produced "mailto:name%40example.com" and
    /// mail clients opened a blank draft. The two halves are escaped separately, which still
    /// neutralises a "?" or "&amp;" hiding inside an address.
    /// </summary>
    public static string ReplyMailto(FormSubmission item)
    {
        var subject = item.Kind == "quote"
            ? "Re: your quote request"
            : "Re: your message";

        var address = item.Email ?? string.Empty;
        var at = address.LastIndexOf('@');
        var escaped = at < 0
            ? Uri.EscapeDataString(address)
            : Uri.EscapeDataString(address[..at]) + "@" + Uri.EscapeDataString(address[(at + 1)..]);

        return $"mailto:{escaped}?subject={Uri.EscapeDataString(subject)}";
    }

    /// <summary>
    /// Names the sender and the date in the delete prompt, so the confirmation says which
    /// message is about to go: the deletion cannot be undone and leaves no trace.
    /// </summary>
    public static string DeleteConfirm(FormSubmission item)
    {
        var who = string.IsNullOrWhiteSpace(item.Name) ? "A sender with no name" : item.Name.Trim();
        var when = item.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        return $"The message from {who} ({when}) will be deleted permanently. This cannot be undone. Delete it?";
    }

    public async Task<IActionResult> OnPostToggleReadAsync(int id, CancellationToken cancellationToken)
    {
        var item = await db.FormSubmissions.FindAsync([id], cancellationToken);
        if (item is not null)
        {
            item.IsRead = !item.IsRead;
            await db.SaveChangesAsync(cancellationToken);
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken cancellationToken)
    {
        var item = await db.FormSubmissions.FindAsync([id], cancellationToken);
        if (item is not null)
        {
            db.FormSubmissions.Remove(item);
            await db.SaveChangesAsync(cancellationToken);
        }

        return RedirectToPage();
    }
}
