# Home page editor (US-072, US-040) — decision D55

The merchant builds the storefront home page from the dashboard ("Page d'accueil"). Until a first publish, a shop keeps
the automatic page of D23 (banner with the shop name and photos, newest products, promotions).

## Sections

| Type | Content | Editable |
|---|---|---|
| `Slider` | up to 5 slides; with no slide, the automatic banner | show / hide, order, slides |
| `FeaturedProducts` | up to 12 products picked and ordered by the merchant | show / hide, order, products |
| `Promotions` | automatic: products with a promo price, newest first, 8 shown | show / hide, order |
| `NewArrivals` | automatic: newest products ("Nouveautés"), 8 shown | show / hide, order |
| `CategoryShowcase` | "Parcourir par catégorie" (US-083, R2) | not yet |

**Automatic page switch:** once a shop has published its own page, it can show the automatic page again
(`PUT /api/v1/store/homepage/automatic { enabled }`, stored in `Stores.UsesAutomaticHomepage`). Its own page stays saved
and comes back when the switch is turned off, or when the page is published again. Audited `Homepage.AutomaticEnabled`
/ `Homepage.AutomaticDisabled`.

Publishing sends the WHOLE page (each editable section exactly once). The previous page is replaced in one transaction,
under a per-shop lock (`ShopLock.Homepage`), and written to the audit log (`Homepage.Updated`).

## Slides

- Image: uploaded first (`POST /api/v1/store/homepage/images`, multipart field `file`), so the editor can preview it.
  JPG or PNG checked by content, 5 MB, 40 megapixels; reduced to 1920 px with a 480 px copy; stored under
  `stores/{storeId}/homepage/` with a random name (the uploaded name is never part of a path).
- Collage: a slide can show 2 or 3 images side by side (`imageIds`, in order; different images). Images can be the
  merchant's uploads or copies of their product photos (`POST /api/v1/store/homepage/images/from-product
  { productId }`: the primary photo is copied into the shop's homepage folder, so the slide keeps it if the product
  changes; picking the same photo again reuses the copy).
- Optional title (80), text (200) and button (30 characters), placed where the merchant chooses on the image
  (`textPosition`: FarLeft, Left, Center, Right, FarRight; Left by default and for slides published before it existed).
  `imageFocus` (Top, Center, Bottom; Center by default) chooses which part of the images stays visible when the
  banner crops them (the banner is about 1920 × 720 on a computer, wider than most photos).
  The storefront wraps long words and shortens a long button, so nothing overflows the banner. A button always leads INSIDE the shop:
  `Catalogue`, `Promotions`, `Category` (+ categoryId) or `Product` (+ productId). No outside address.
- A linked category or product is not a foreign key. If it is deleted or hidden later, the public page sends the
  button to the catalogue.
- Clean-up: an image is deleted (row and files) as soon as a publish no longer uses it, and an upload never used in a
  published slide is deleted after 24 hours (at the next upload or publish). A shop keeps at most 30 banner images.

## Featured products

Any product of the shop can be picked (unique, in order). The editor shows each one's status; visitors only see the
ACTIVE ones. Deleting a product removes it from the home page (cascade).

## Security

- Editor: `themes.manage` in the current shop (Owner, Administrateur). The shop comes from the server-side tenant.
- Images, categories and products are looked up through the tenant filter: those of another shop do not exist
  (field error). Rows point to each other with `(Id, StoreId)` keys, so a row can only use a row of the same shop.
- Public page: `GET /api/v1/storefront/homepage` on the shop's own address; only visible sections, slides and active
  products. No cost price, no hidden product.

## API

| Method | Path | Body / result |
|---|---|---|
| GET | `/api/v1/store/homepage` | `HomepageEditorDto` (isCustomized, publishedAt, sections, slides, featuredProducts) |
| PUT | `/api/v1/store/homepage/automatic` | `{ enabled }` → `HomepageEditorDto` (400 if never published) |
| PUT | `/api/v1/store/homepage` | `{ sections: [{type, isVisible}], slides: [{imageId, title, text, buttonLabel, linkType, linkCategoryId, linkProductId}], featuredProductIds: [] }` |
| POST | `/api/v1/store/homepage/images/from-product` | `{ productId }` → `HomepageImageDto` (copy of its photo) |
| POST | `/api/v1/store/homepage/images` | multipart `file` → `HomepageImageDto` (201) |
| GET | `/api/v1/storefront/homepage` | `PublicHomepageDto` (visible sections, slides, active featured products) |

Field errors: `sections`, `slides`, `slides[i].image|title|text|buttonLabel|link`, `featuredProducts`, `file`.

## Database (migration `AddHomepage`, add-only)

`HomepageSections` (unique StoreId + Type), `HomepageImages`, `HomepageSlides` (image: restrict), `HomepageFeaturedProducts`
(unique StoreId + ProductId, product: cascade). All tenant-owned.
