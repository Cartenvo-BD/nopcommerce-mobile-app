#nullable disable
using System.Text.Json.Serialization;

namespace Cartenvo.Plugin.Misc.NativeApp.Screens;

// The nopapp.screen/1 document. The native app draws blocks in order and skips any block "type" it does not know,
// so new block types can ship from the plugin without an app update. Renaming or removing a field is a breaking
// change: bump the schema (nopapp.screen/2) and NativeAppSettings.MinAppVersion instead.
// Prices are display strings formatted by nopCommerce (currency, tax display, "Call for price"); the app never
// formats money itself.
//
// This file is also compiled into the native app (linked from app/Cartenvo.NativeApp.Mobile), so it must depend on
// nothing but System.Text.Json.

public static class SchemaIds
{
    public const string Screen = "nopapp.screen/1";

    public const string Error = "nopapp.error/1";

    public const string Lookup = "nopapp.lookup/1";

    public const string Suggest = "nopapp.suggest/1";

    public const string Cart = "nopapp.cart/1";

    public const string Route = "nopapp.route/1";

    public const string Newsletter = "nopapp.newsletter/1";

    public const string Auth = "nopapp.auth/1";

    /// <summary>The build manifest: what a store's own app build needs (name, colour, icon, app IDs).</summary>
    public const string Manifest = "nopapp.manifest/1";
}

public sealed record ScreenDocument
{
    [JsonPropertyOrder(-3)]
    public string Schema { get; init; } = SchemaIds.Screen;

    [JsonPropertyOrder(-2)]
    public required string Screen { get; init; }

    [JsonPropertyOrder(-1)]
    public required StoreInfo Store { get; init; }

    /// <summary>The screen's heading (the category name, the search words); null when the app names it.</summary>
    public string Title { get; init; }

    /// <summary>Weak ETag of the document without this field; also sent as the ETag header.</summary>
    public string Etag { get; set; }

    public int TtlSeconds { get; init; }

    public string MinAppVersion { get; init; }

    public required IReadOnlyList<Block> Blocks { get; init; }

    /// <summary>The store's header as its website draws it; the app's top bar follows it. Null from older plugins.</summary>
    public StoreHeader Header { get; init; }
}

public sealed record StoreInfo(int Id, string Lang, string Currency);

/// <summary>
/// The website's header: its logo (the store's logo, else the theme's), background and text colours (from the theme's
/// settings, else white and dark grey) and accent (the app colour). Colours are #RRGGBB.
/// </summary>
/// <param name="Name">The store's name: the title when there is no logo, and the logo's description.</param>
public sealed record StoreHeader(string Name, string LogoUrl, string Background, string Foreground, string Accent);

/// <summary>The nopapp.error/1 body of every non-2xx answer.</summary>
public sealed record ErrorDocument(string Schema, string Code, string Message);

/// <summary>
/// The nopapp.lookup/1 answer of GET /app/v1/barcode?code=…: the product a scanned barcode belongs to, and what
/// the app does with it. No match is a 404 nopapp.error/1 with code "not_found".
/// </summary>
public sealed record LookupDocument(string Schema, string Code, int ProductId, string Name, AppAction Action);

/// <summary>
/// The nopapp.suggest/1 answer of GET /app/v1/search/suggest?q=…: the products the website's search box would
/// suggest for these words. <see cref="More"/> is true when there are more results than suggestions. Empty for words
/// shorter than the store's minimum search length.
/// </summary>
public sealed record SuggestDocument(string Schema, string Query, IReadOnlyList<Suggestion> Items, bool More)
{
    /// <summary>
    /// The store's search panel, when it has one (Cartenvo Advanced Search): its sections in order (key "products",
    /// "categories", "brands", "suggestions", "popular", "quickAccess"…), also for an empty query (what it shows before
    /// anything is typed). Null: show <see cref="Suggestion"/> items only.
    /// </summary>
    public IReadOnlyList<SuggestSection> Sections { get; init; }

    /// <summary>All products matching (0: not known).</summary>
    public int Total { get; init; }

    /// <summary>The words the suggestions are for when the store corrected the typed ones ("jeans" for "jeens").</summary>
    public string Corrected { get; init; }

    /// <summary>The words "all results" searches for (corrected, filters left out); null: the typed words.</summary>
    public string SearchFor { get; init; }

    /// <summary>Where submitting these words goes instead of the results (a merchandising redirect); null: the results.</summary>
    public AppAction Redirect { get; init; }
}

public sealed record SuggestSection(string Key, string Title, IReadOnlyList<Suggestion> Items);

/// <param name="Subtitle">A line under the title (a product's brand, a category's parent).</param>
/// <param name="Price">The price as the store formats it, when the suggestion is a product.</param>
public sealed record Suggestion(string Title, string ImageUrl, AppAction Action, string Subtitle = null, string Price = null, string OldPrice = null);

/// <summary>
/// The nopapp.cart/1 answer of GET /app/v1/cart: what the website's header shows next to "Shopping cart" (the
/// quantities of the customer's cart in this store added up), for the app's Cart tab badge.
/// </summary>
public sealed record CartDocument(string Schema, int Count);

/// <summary>
/// The nopapp.route/1 answer of GET /app/v1/route?url=…: what the app does with a store link it was opened with
/// (an App Link or Universal Link from an email or another app): the native screen for it, or the page in the
/// app-mode web view.
/// </summary>
public sealed record RouteDocument(string Schema, string Url, AppAction Action);

/// <summary>
/// Body of POST /app/v1/account/delete: the signed-in customer's password, asked again before the account is
/// permanently deleted (204).
/// </summary>
public sealed record AccountDeletion(string Password);

/// <summary>
/// Body of POST /app/v1/devices (register the phone's push token for the signed-in customer, 204) and of DELETE
/// /app/v1/devices (forget it). Platform is "android" or "ios". A push notification's data carries "action": an
/// <see cref="AppAction"/> as JSON, run when the notification is tapped.
/// </summary>
public sealed record DeviceRegistration(string Token, string Platform);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(BannerCarouselBlock), "banner_carousel")]
[JsonDerivedType(typeof(CategoryGridBlock), "category_grid")]
[JsonDerivedType(typeof(ProductCarouselBlock), "product_carousel")]
[JsonDerivedType(typeof(LinkListBlock), "link_list")]
[JsonDerivedType(typeof(ProductGridBlock), "product_grid")]
[JsonDerivedType(typeof(HtmlZoneBlock), "html_zone")]
[JsonDerivedType(typeof(TextBlock), "text")]
[JsonDerivedType(typeof(CountdownBlock), "countdown")]
[JsonDerivedType(typeof(FeatureGridBlock), "feature_grid")]
[JsonDerivedType(typeof(ProductTabsBlock), "product_tabs")]
[JsonDerivedType(typeof(PromoCardsBlock), "promo_cards")]
[JsonDerivedType(typeof(TestimonialsBlock), "testimonials")]
[JsonDerivedType(typeof(StatsBlock), "stats")]
[JsonDerivedType(typeof(NewsletterBlock), "newsletter")]
public abstract record Block
{
    /// <summary>Stable within a screen (e.g. "home.featured"); lets the app keep scroll position and log taps.</summary>
    [JsonPropertyOrder(-1)]
    public required string Id { get; init; }
}

public sealed record BannerCarouselBlock : Block
{
    /// <summary>Null when the slider does not advance by itself.</summary>
    public int? AutoplayMs { get; init; }

    /// <summary>Width ÷ height of the pictures (2 for 1200 × 600); null: the app's default height.</summary>
    public double? AspectRatio { get; init; }

    /// <summary>Null: a slider, one picture at a time. "stack": every picture, one under another.</summary>
    public string Layout { get; init; }

    public required IReadOnlyList<Banner> Items { get; init; }
}

/// <param name="Caption">Text the website writes over the picture (a theme's banners); null: the picture says it all.</param>
public sealed record Banner(string ImageUrl, string Alt, string Title, AppAction Action, BannerCaption Caption = null);

/// <summary>
/// The words on a banner, drawn over the picture's left side: a small line, the heading (line breaks kept), a line
/// of text, a price, and a button label. <see cref="EndsAt"/> (UTC) adds a timer counting down to it; the app hides
/// the banner once it has passed.
/// </summary>
public sealed record BannerCaption
{
    public string Kicker { get; init; }
    public string Heading { get; init; }
    public string Text { get; init; }
    public string Price { get; init; }
    public string OldPrice { get; init; }
    public string Button { get; init; }
    public DateTime? EndsAt { get; init; }

    /// <summary>Null: the words on the picture's left side. "end": on its right side (the picture's subject is on the left).</summary>
    public string Align { get; init; }
}

/// <summary>Short selling points ("Free shipping", "30-day returns"), two per row.</summary>
public sealed record FeatureGridBlock : Block
{
    public string Title { get; init; }

    public required IReadOnlyList<Feature> Items { get; init; }
}

/// <param name="Icon">The theme's icon name ("truck", "return", "ruler", "shield"…); the app draws the ones it knows.</param>
public sealed record Feature(string Title, string Text, string ImageUrl, string Icon, AppAction Action)
{
    /// <summary>The theme's own icon for it as vector paths (a TechOrbit selling point's SVG); drawn before <see cref="ImageUrl"/>.</summary>
    public VectorIcon Vector { get; init; }
}

/// <summary>
/// Promotion cards, one under another, each drawn the way the theme draws it: words and a button with a picture of the
/// product (a hero card, a promo card, a featured product).
/// </summary>
public sealed record PromoCardsBlock : Block
{
    public string Title { get; init; }

    public required IReadOnlyList<PromoCard> Items { get; init; }
}

/// <summary>
/// One promotion card. <see cref="Layout"/>: null, the words on the left and the picture (a product cut-out, fitted)
/// on the right; "top", the words centred above the picture, which fills the card's width; "overlay", the picture
/// fills the card and the words sit centred over its top. A tap anywhere runs <see cref="Action"/>.
/// </summary>
public sealed record PromoCard
{
    public string Layout { get; init; }

    /// <summary>The card's colour (#RRGGBB); null: a light grey.</summary>
    public string Background { get; init; }

    public string Title { get; init; }

    public string Text { get; init; }

    public string ImageUrl { get; init; }

    /// <summary>Width ÷ height of the picture area; null: the app's default for the layout.</summary>
    public double? AspectRatio { get; init; }

    public string Price { get; init; }

    public string OldPrice { get; init; }

    /// <summary>The button's text; null: no button (the card itself still opens <see cref="Action"/>).</summary>
    public string Button { get; init; }

    /// <summary>"link": the button drawn as a text link with an arrow; null: a filled, rounded button.</summary>
    public string ButtonStyle { get; init; }

    /// <summary>Small selling points under the button ("24 months EMI"), each with its picture or icon.</summary>
    public IReadOnlyList<Feature> Chips { get; init; }

    public AppAction Action { get; init; }
}

/// <summary>What customers say: each quote with its author's name, photo and star rating, one card each.</summary>
public sealed record TestimonialsBlock : Block
{
    public string Title { get; init; }

    public required IReadOnlyList<Testimonial> Items { get; init; }
}

/// <param name="Rating">0 to 5 stars; 0: none shown.</param>
public sealed record Testimonial(string Quote, string Author, string ImageUrl, int Rating);

/// <summary>Big numbers with a word each ("1000+ Happy customers"), one card each.</summary>
public sealed record StatsBlock : Block
{
    public string Title { get; init; }

    public required IReadOnlyList<Stat> Items { get; init; }
}

public sealed record Stat(string Value, string Label);

/// <summary>
/// The newsletter sign-up: a heading, an email field and a button, over <see cref="ImageUrl"/> when there is one.
/// The app posts the address to POST /app/v1/newsletter (<see cref="NewsletterSignup"/>) and shows the store's answer.
/// </summary>
public sealed record NewsletterBlock : Block
{
    public string Title { get; init; }

    public string Text { get; init; }

    public string Placeholder { get; init; }

    public required string Button { get; init; }

    public string ImageUrl { get; init; }
}

/// <summary>Body of POST /app/v1/newsletter; the answer is <see cref="NewsletterResult"/>.</summary>
public sealed record NewsletterSignup(string Email);

/// <summary>The store's answer to a newsletter sign-up: <see cref="Message"/> is shown either way.</summary>
public sealed record NewsletterResult(string Schema, bool Success, string Message);

/// <summary>
/// GET /app/v1/auth: what the app's sign-in screen shows. <see cref="PasswordLogin"/> is false when the website's
/// login needs something the app can't show (a CAPTCHA): the app then offers the website's login page
/// (<see cref="LoginUrl"/>) next to the social buttons.
/// </summary>
public sealed record AuthOptions(string Schema, bool UsernamesEnabled, bool PasswordLogin, IReadOnlyList<AuthMethod> Methods,
    string LoginUrl, string RegisterUrl, string ForgotPasswordUrl)
{
    /// <summary>The texts of the sign-in screen, in the customer's language.</summary>
    public IReadOnlyDictionary<string, string> Texts { get; init; }
}

/// <summary>
/// A store sign-in method (an external authentication plugin). <see cref="Kind"/> picks the button's look: "google",
/// "facebook", "apple", or null for any other method (its name and <see cref="IconUrl"/>).
/// </summary>
public sealed record AuthMethod(string Id, string Name, string Kind, string IconUrl);

/// <summary>Body of POST /app/v1/auth/login; the answer is <see cref="AuthResult"/>.</summary>
public sealed record LoginRequest(string UsernameOrEmail, string Password);

/// <summary>
/// Body of POST /app/v1/auth/exchange: the one-time code the browser sign-in returned to the app, and the secret
/// (<see cref="Verifier"/>) whose SHA-256 the app sent when it started.
/// </summary>
public sealed record CodeExchange(string Code, string Verifier);

/// <summary>
/// The answer to a sign-in. On success the customer cookie is signed in. Otherwise <see cref="Message"/> is the
/// store's message; <see cref="Code"/> "website" means the sign-in must finish on the website's login page
/// (two-step verification).
/// </summary>
public sealed record AuthResult(string Schema, bool Success, string Code, string Message);

/// <summary>
/// Products in tabs ("Featured", "Best sellers", "New in"): the first tab's products are shown, a tap on another tab
/// shows its own.
/// </summary>
public sealed record ProductTabsBlock : Block
{
    public string Title { get; init; }

    /// <summary>Null: one row that scrolls sideways. "grid": two per row.</summary>
    public string Layout { get; init; }

    /// <summary>"See all" for the whole block; null: each tab's own <see cref="ProductTab.More"/>.</summary>
    public AppAction More { get; init; }

    public string MoreLabel { get; init; }

    public required IReadOnlyList<ProductTab> Tabs { get; init; }
}

public sealed record ProductTab(string Title, IReadOnlyList<ProductCard> Items, AppAction More);

public sealed record CategoryGridBlock : Block
{
    public string Title { get; init; }

    /// <summary>Null: tiles two per row. "row": round pictures in one row that scrolls sideways.</summary>
    public string Layout { get; init; }

    public required IReadOnlyList<CategoryTile> Items { get; init; }
}

public sealed record CategoryTile(int Id, string Name, string ImageUrl, AppAction Action);

public sealed record ProductCarouselBlock : Block
{
    public string Title { get; init; }

    /// <summary>
    /// Null: one row that scrolls sideways. "grid": two per row, all items shown. "list": one per row, a small
    /// picture beside the name and price. Apps that don't know a layout draw a row.
    /// </summary>
    public string Layout { get; init; }

    /// <summary>Opens the whole list ("See all" next to the title); null when there is no such page.</summary>
    public AppAction More { get; init; }

    /// <summary>The text of the <see cref="More"/> link.</summary>
    public string MoreLabel { get; init; }

    public required IReadOnlyList<ProductCard> Items { get; init; }
}

public sealed record ProductCard
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public string ImageUrl { get; init; }

    /// <summary>Null when prices are hidden from this customer.</summary>
    public string Price { get; init; }

    /// <summary>The struck-through price, when nopCommerce shows one.</summary>
    public string OldPrice { get; init; }

    public Rating Rating { get; init; }

    /// <summary>"new" when the product is marked as new; more badges can follow.</summary>
    public string Badge { get; init; }

    /// <summary>A small line above the name (the product's category, as a theme's product box shows it).</summary>
    public string Subtitle { get; init; }

    /// <summary>A saving shown on the picture ("12% OFF"), as the theme's product box shows it.</summary>
    public string Discount { get; init; }

    public required AppAction Action { get; init; }
}

/// <summary>
/// The products of a category or search, one page at a time. The app asks for the next page with the same screen
/// and <c>cursor=</c><see cref="NextCursor"/>; that answer holds only this block. Null <see cref="NextCursor"/>: no
/// more pages.
/// </summary>
public sealed record ProductGridBlock : Block
{
    public string Title { get; init; }

    public required IReadOnlyList<ProductCard> Items { get; init; }

    public string NextCursor { get; init; }

    /// <summary>All matching products, across pages.</summary>
    public int TotalCount { get; init; }

    /// <summary>The store's sort orders (null when sorting is off); the app sends the chosen one as <c>orderby=</c>.</summary>
    public IReadOnlyList<SortOption> SortOptions { get; init; }

    /// <summary>The store's "Sort by" text.</summary>
    public string SortLabel { get; init; }

    /// <summary>Shown instead of products when there are none (no results, search words too short).</summary>
    public string Message { get; init; }

    /// <summary>
    /// The filters the website shows next to these products (the category's filterable specification attributes,
    /// its manufacturers); null when there are none. The app sends each group's chosen values as
    /// <c>{param}=1,2,3</c> with every request for this screen, later pages included.
    /// </summary>
    public IReadOnlyList<FilterGroup> Filters { get; init; }

    /// <summary>The filter button's text.</summary>
    public string FilterLabel { get; init; }
}

public sealed record SortOption(int Value, string Label, bool Selected);

/// <summary>
/// One filter, like "Screen size" or "Manufacturer". <see cref="Param"/> is the query parameter for its chosen
/// values ("specs", "ms"); several groups may share one, and then their values are sent together.
/// </summary>
public sealed record FilterGroup(string Param, string Name, IReadOnlyList<FilterOption> Options);

/// <summary>A filter value; <see cref="Color"/> is "#RRGGBB" for colour squares, else null.</summary>
public sealed record FilterOption(int Value, string Label, bool Selected, string Color = null);

/// <summary>
/// What the store's widget plugins render into a widget zone (e.g. home_page_bottom), as the website would show it.
/// The app draws it in a small web view with the store as base URL; links in it open like any store page.
/// </summary>
public sealed record HtmlZoneBlock : Block
{
    public required string Zone { get; init; }

    /// <summary>A heading above the content (a topic's title); null: none.</summary>
    public string Title { get; init; }

    public required string Html { get; init; }

    /// <summary>Height to reserve before the content is measured, in device-independent pixels; null: app default.</summary>
    public int? HeightHint { get; init; }
}

/// <summary>A heading and a paragraph of plain text (line breaks kept); a tap runs <see cref="Action"/> when set.</summary>
public sealed record TextBlock : Block
{
    public string Title { get; init; }

    public string Text { get; init; }

    public AppAction Action { get; init; }
}

/// <summary>
/// A sale or launch with a timer: the heading, a line of text and the days, hours, minutes and seconds left until
/// <see cref="EndsAt"/> (UTC). The app hides it once that time has passed. <see cref="Color"/> is the background
/// (#RRGGBB); null: the app colour.
/// </summary>
public sealed record CountdownBlock : Block
{
    public string Title { get; init; }

    public string Text { get; init; }

    public required DateTime EndsAt { get; init; }

    public string Color { get; init; }

    public AppAction Action { get; init; }
}

/// <summary>
/// A list of rows, like a menu: the store's main menu (categories screen), a footer menu or the account links (more
/// screen).
/// </summary>
public sealed record LinkListBlock : Block
{
    public string Title { get; init; }

    public required IReadOnlyList<LinkRow> Items { get; init; }

    /// <summary>
    /// How the rows are drawn: null, rows whose sub-items open a list of their own; "expand", rows whose sub-items
    /// open in place under them, like a website's phone menu (a row's title runs its action, its +/− button opens
    /// the sub-items); "icons", the rows' icons side by side (social links). Apps that don't know a layout draw rows.
    /// </summary>
    public string Layout { get; init; }
}

/// <summary>
/// One row of a <see cref="LinkListBlock"/>. A row with <see cref="Children"/> opens a list of them (its own
/// <see cref="Action"/>, when set, becomes that list's first row, e.g. "All Electronics"); otherwise it runs its
/// action. A row with neither is plain text.
/// </summary>
public sealed record LinkRow(string Title, string Subtitle, string ImageUrl, AppAction Action, IReadOnlyList<LinkRow> Children)
{
    /// <summary>The website's icon for the row (a theme's menu icon), drawn in the store's colour.</summary>
    public VectorIcon Icon { get; init; }
}

/// <summary>
/// A line icon as vector paths, from a theme's SVG icons: the app draws it natively at any size, in its own colour
/// (the SVG's currentColor). Path data is SVG path syntax, one command per group of arguments, spaces between.
/// </summary>
/// <param name="ViewBox">"minX minY width height", as the SVG's viewBox.</param>
public sealed record VectorIcon(string ViewBox, IReadOnlyList<VectorPath> Paths);

/// <param name="Fill">Filled with the colour (else outline only).</param>
/// <param name="StrokeWidth">The outline's width in viewBox units; 0 for none.</param>
/// <param name="EvenOdd">The SVG's fill-rule="evenodd" (else nonzero).</param>
/// <param name="Opacity">The SVG's opacity for this shape (a two-tone icon's lighter part); 1: solid.</param>
public sealed record VectorPath(string D, bool Fill, double StrokeWidth, bool EvenOdd = false, double Opacity = 1);

/// <summary>Average of 1–5 stars, rounded to one decimal.</summary>
public sealed record Rating(decimal Average, int Count);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(OpenScreenAction), "open_screen")]
[JsonDerivedType(typeof(OpenWebAction), "open_web")]
public abstract record AppAction;

/// <summary>
/// Opens a native screen. An app that does not have that screen yet opens <see cref="FallbackUrl"/> in the
/// app-mode web view instead. <see cref="Query"/> carries the screen's other parameters, escaped ("q=shoes" for
/// search); null when it has none.
/// </summary>
public sealed record OpenScreenAction(string Screen, int Id, string FallbackUrl, string Query = null) : AppAction;

/// <summary>Opens a store page (product page, cart, checkout) in the app-mode web view.</summary>
public sealed record OpenWebAction(string Url) : AppAction;
