# .NET Content Backend

[![CI](https://github.com/Sacrerhaps/.NET-Content-Backend/actions/workflows/ci.yml/badge.svg)](https://github.com/Sacrerhaps/.NET-Content-Backend/actions/workflows/ci.yml)

Runs in production at https://medioro.es (public site; the admin panel is behind login).

An ASP.NET Core Razor Pages backend and admin panel for a small multi-language site. Editors change texts, images, products and pages. Layout stays in code. Data lives in PostgreSQL through EF Core, accounts use ASP.NET Identity, logs go through Serilog.

This repository holds the backend and the panel. It also holds a small neutral public site, a fictional ceramics studio, so the panel has something to edit and preview.

I later built a larger panel on the same stack for a shop: [.NET Commerce Backend](https://github.com/Sacrerhaps/.NET-Commerce-Backend). Its README compares the two.

![Admin page editor with a vetted template and its text fields](docs/images/admin-page-editor.png)

![Translation screen with the English source beside the Spanish text](docs/images/admin-translations.png)

## Why it exists

A site with a few dozen pages is usually one of two things. It is hard-coded, so every wording change goes through a developer. Or it sits on a page builder, and sooner or later someone drags a section somewhere that breaks the layout.

This project splits the two. The layout of every page is Razor code and cannot be edited from the panel. What the panel edits is the content inside slots the code declares: a heading, a paragraph, a photograph, a switch that shows or hides a section. An editor cannot add, remove or reorder sections, because nothing in the database says what a section is.

Languages work the same way. A language other than the default goes live only when every text slot of the fixed pages has a value in it. Until then it is a 404 for visitors, absent from the language switcher, the hreflang tags and the sitemap, and an admin can still open it to review.

## Run it

You need the .NET SDK named in `global.json`. Development needs no database server and no Docker.

```
export Admin__Email=you@example.test
export Admin__Password='choose-at-least-12-characters'
dotnet run --project src/ContentBackend.Web
```

Open http://localhost:5183 for the site and http://localhost:5183/admin/login for the panel. The Development settings use SQLite in a file called `content-backend.db` next to the project. The schema is created from the model on first start, together with the sample content and the first admin account. The admin variables are only read while no admin exists.

For PostgreSQL, set the connection string and leave the provider at its default:

```
export ConnectionStrings__Default='Host=localhost;Database=content_backend;Username=content_backend'
export Database__Provider=Postgres
```

Put the database password in the connection string through your own secret store, not in a file in the repository. Migrations run at startup.

### Tests

```
dotnet test
```

This runs 249 tests. They boot the real application against a throwaway SQLite file, so they need nothing else. Setting `TEST_POSTGRES_CONNECTION` to a PostgreSQL connection string runs the same tests against that server with the real migrations. The CI workflow does both. The seeding tests create extra databases, so the account in that connection string needs permission to do that.

### Configuration

| Key | Meaning |
| --- | --- |
| `ConnectionStrings:Default` | Database connection string. |
| `Database:Provider` | `Postgres` (default) or `Sqlite`. |
| `Admin:Email`, `Admin:Password` | First admin, created only while the database has none. |
| `Email:Host`, `Port`, `EnableSsl`, `User`, `Password`, `From`, `To` | SMTP for form notifications and password reset. With no host, mail is skipped and logged. |
| `Media:Path` | Where uploads are stored. Defaults to `media` under the content root. |
| `DataProtection:KeysPath` | Directory for the cookie and antiforgery keys, for deployments that rebuild containers. |
| `RateLimiting:LoginPermitLimit`, `FormPermitLimit` | Posts per minute and client (defaults 8 and 5). |
| `Identity:ExtraUserNameCharacters` | Extra letters allowed in login names, for addresses with accents. |
| `Localization:IdentityErrors` | `tr` switches Identity validation messages to Turkish. |

## How it works

### Slots and content rows

`Data/SectionSlots.cs` declares each fixed page and its slots: key, kind (text, paragraph, image, toggle), label and the default written in code, plus compiled translations. The `SectionContents` table stores only values an editor changed. Saving a value that equals the default, or an empty value, deletes the row, so "reset" is just clearing the field. `SectionContentService` resolves a slot per request: the saved text for the visitor's language, then the compiled text for that language, then the default language.

### Pages with vetted layouts

A page created in the panel lives at `/p/{slug}` and picks one of six templates in `Data/PageTemplates.cs`: standard, wide cover, plain, steps, two columns and before/after. Each template declares which images and fields it uses, and the form, the translation screen and the public page all read that one table. A template that needs an image refuses to save without it. Body text is plain text: blank lines split paragraphs, `## 01 | Title` starts a section, `[image: /media/x.png]` on its own line becomes a figure, and `**bold**` is the only inline mark (`TextBlocks`).

### Translations

Products and pages keep their default-language text on the row. Other languages are rows in a `Translations` table keyed by entity, field and culture. `ContentLocalizer` loads the rows for the current culture once per request and falls back to the stored text for any field that is missing or blank. The translation screens show the source text beside each field and warn when a translation drops an image or a section heading.

### Cultures

English is the default and has no URL prefix. Spanish, Turkish and Arabic are prefixed (`/es`, `/tr`, `/ar`). `CulturePrefixMiddleware` moves the prefix onto the path base, so routing sees culture-free paths and generated links keep the language. Arabic is right to left and its `CultureInfo` is built by hand to pin the Gregorian calendar and Latin digits. Several pieces are deliberate Turkish support: slug transliteration (dotless i, breve, cedilla), spelled-out numbers, and an optional Identity error describer.

### Hiding pages

`SitePageVisibility` lists the fixed pages an editor may hide. `HiddenPageMiddleware` answers 404 to visitors, and the menu, footer, sitemap and buttons stop linking to the page. Admins still open it.

### Media

Uploads are checked by extension, content type and size, stored under `Media:Path` and served from `/media`. The media screen lists every image the site uses, with where it is used (products, pages, slots, translations, logos). Deleting a file that is still referenced is refused until the panel has listed what would break and the editor confirms. `tools/make_image_variants.py` writes AVIF copies and a manifest; a request for `/img/x.png?w=800` gets the copy when the browser accepts AVIF and the original otherwise.

### Accounts and forms

Every page under `/admin` needs the `Admin` role unless it is named as anonymous (login, denied, forgot, reset). Login and the public forms are rate limited per client, with IPv6 clients grouped by /64. Password reset never reveals whether an address exists. The account screen changes the password and the login email. Contact and quote forms use a honeypot field, save the message before sending any mail, and send an automatic reply with fixed text so nothing a visitor types is relayed. A background service deletes messages older than the retention period set in the panel.

### The rest

Maintenance mode answers 503 with a holding page in the visitor's language while admins keep working. Responses carry a CSP without inline script, plus the usual headers. `/robots.txt`, `/sitemap.xml` with hreflang alternates, and `/health` are built in. The error page has its own copy in every culture, so it renders even when the database is the thing that failed.

## Limits

- One administrator. There is no role beyond `Admin`, no audit log and no version history of content.
- Adding a slot or a template is a code change.
- Uploads are stored as sent: no resizing, and files live on local disk.
- SQLite is for development and tests. It has no migrations here; the schema is created from the model. Production is PostgreSQL.
- The public site is a demo with plain CSS. Replace the pages and styles for a real site and keep the slot and page mechanism.
- Adding a language means editing `SupportedCultures`, the error copy and the maintenance text, and writing the slot translations.
- The test run does not include a browser. Pages are checked as HTML over HTTP.

## Layout

```
src/ContentBackend.Web/
  Data/              entities, slot declarations, templates, seeding, migrations in Migrations/
  Infrastructure/    middleware, text parsing, culture handling, SEO endpoints
  Services/          settings, content slots, media, localization, mail, retention job
  Pages/             public pages, shared layouts
  Pages/Admin/       the panel (17 pages, 2 partials)
  wwwroot/           styles, admin script, placeholder images
tests/ContentBackend.Web.Tests/
tools/               placeholder image and AVIF variant scripts
```

## License

MIT. See `LICENSE`.
