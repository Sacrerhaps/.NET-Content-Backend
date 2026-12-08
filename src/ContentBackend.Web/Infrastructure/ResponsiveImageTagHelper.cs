using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace ContentBackend.Web.Infrastructure;

/// <summary>
/// Gives every public &lt;img&gt; of a library photo a srcset of its light copies, so a
/// browser downloads the size it will show instead of the 2000 px original. Views say how
/// wide the image is drawn with a sizes attribute; without one it assumes the full width,
/// which is never smaller than needed. The panel is left alone: its thumbnails would pick
/// copies by the window width and load more, not less.
/// </summary>
[HtmlTargetElement("img", Attributes = "src")]
public sealed class ResponsiveImageTagHelper(ImageVariants variants) : TagHelper
{
    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    /// <summary>Bound so Razor hands over the evaluated path, not an HTML fragment; a bound
    /// attribute leaves the output, so it is written back first.</summary>
    [HtmlAttributeName("src")]
    public string? Src { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.SetAttribute("src", Src);
        if (output.Attributes.ContainsName("srcset")
            || ViewContext.HttpContext.Request.Path.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (variants.Srcset(Src) is not { } srcset)
        {
            return;
        }

        output.Attributes.SetAttribute("srcset", srcset);
        if (!output.Attributes.ContainsName("sizes"))
        {
            output.Attributes.SetAttribute("sizes", "100vw");
        }
    }
}
