import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { routes } from '@/app/router'
import { renderRoutes } from '@/test/render'
import {
  callsTo,
  fakeApi,
  jsonResponse,
  problemResponse,
} from '@/test/fake-api'
import { merchantSession } from '@/test/auth-fixtures'
import {
  resetSessionForTests,
  startSession,
} from '@/features/auth/session/session'
import { storefrontRoutes } from '@/features/storefront/router'
import { setCurrentShop } from '@/features/storefront/shop'
import { resetCustomerSessionForTests } from '@/features/storefront/customer/customer-session'
import type {
  PublicHomepage,
  PublicProductListItem,
  StorefrontInfo,
} from '@/features/storefront/api/types'
import type { ProductListItem } from '@/features/catalogue/products/products-api'
import type { HomepageEditor, HomepageImage } from './homepage-api'
import { moveItem, toSaveInput, draftFrom } from './homepage-draft'

function signIn(permissions = ['themes.manage', 'products.read']) {
  const session = merchantSession()
  startSession({ ...session, store: { ...session.store!, permissions } })
}

const automatic: HomepageEditor = {
  isCustomized: false,
  showsAutomaticPage: true,
  publishedAt: null,
  sections: [
    { type: 'Slider', isVisible: true },
    { type: 'FeaturedProducts', isVisible: true },
    { type: 'NewArrivals', isVisible: true },
    { type: 'Promotions', isVisible: true },
  ],
  slides: [],
  featuredProducts: [],
}

const banner: HomepageImage = {
  id: 31,
  url: '/media/stores/7/homepage/a.jpg',
  thumbnailUrl: '/media/stores/7/homepage/a_thumb.jpg',
  width: 1920,
  height: 800,
}

function product(overrides: Partial<ProductListItem> = {}): ProductListItem {
  return {
    id: 1,
    name: 'Robe Jasmine',
    sku: 'R-01',
    categoryId: null,
    categoryName: null,
    price: 120,
    promoPrice: null,
    stockQuantity: 4,
    lowStockThreshold: 5,
    stockLevel: 'Low',
    status: 'Active',
    variantCount: 0,
    thumbnailUrl: null,
    ...overrides,
  }
}

const list = (items: ProductListItem[]) => ({
  items,
  page: 1,
  pageSize: 20,
  total: items.length,
  totalPages: 1,
})

function api(
  page: HomepageEditor = automatic,
  extra: Parameters<typeof fakeApi>[0] = {}
) {
  return fakeApi({
    'GET /store/homepage': () => jsonResponse(page),
    'PUT /store/homepage': ({ body }) =>
      jsonResponse({
        ...page,
        isCustomized: true,
        showsAutomaticPage: false, // publishing puts the own page online
        publishedAt: '2026-12-21T08:00:00Z',
        sections: (body as { sections: HomepageEditor['sections'] }).sections,
      }),
    'POST /store/homepage/images': () => jsonResponse(banner, 201),
    'PUT /store/homepage/automatic': ({ body }) =>
      jsonResponse({
        ...page,
        showsAutomaticPage: (body as { enabled: boolean }).enabled,
      }),
    'GET /products': () =>
      jsonResponse(
        list([
          product(),
          product({ id: 2, name: 'Kaftan Medina', promoPrice: 99 }),
          product({ id: 3, name: 'Robe cachée', status: 'Inactive' }),
        ])
      ),
    'GET /categories': () =>
      jsonResponse([
        {
          id: 4,
          name: 'Robes',
          parentId: null,
          productCount: 2,
          childCount: 0,
        },
      ]),
    ...extra,
  })
}

const bodyOf = (fetchMock: ReturnType<typeof fakeApi>) =>
  JSON.parse(String(callsTo(fetchMock, 'PUT /store/homepage')[0][1]?.body))

beforeEach(() => resetSessionForTests({ status: 'anonymous' }))
afterEach(() => {
  vi.unstubAllGlobals()
  resetSessionForTests()
})

describe('home page editor', () => {
  it('starts from the automatic page and publishes it', async () => {
    signIn()
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/homepage')

    expect(await screen.findByText('Page automatique')).toBeInTheDocument()
    const sections = screen.getByRole('list', { name: 'Sections de la page' })
    expect(
      within(sections)
        .getAllByRole('listitem')
        .map((li) => li.querySelector('p')?.textContent)
    ).toEqual([
      'Bannière (slider)',
      'Produits vedettes',
      'Nouveautés',
      'Promotions',
    ])
    expect(
      screen.getByText(
        /Aucune diapositive : vos visiteurs voient la bannière automatique/
      )
    ).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Publier' }))

    await waitFor(() =>
      expect(callsTo(fetchMock, 'PUT /store/homepage')).toHaveLength(1)
    )
    expect(bodyOf(fetchMock)).toEqual({
      sections: automatic.sections,
      slides: [],
      featuredProductIds: [],
    })
    expect(await screen.findByText(/Publiée le/)).toBeInTheDocument()
  })

  it('reorders and hides sections, and the preview follows', async () => {
    signIn()
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/homepage')

    await user.click(
      await screen.findByRole('button', {
        name: 'Monter la section Promotions',
      })
    )
    const hide = screen.getByRole('switch', {
      name: 'Afficher la section Nouveautés',
    })
    expect(hide).toHaveAttribute('aria-checked', 'true')
    await user.click(hide)
    expect(hide).toHaveAttribute('aria-checked', 'false')
    expect(screen.getByText('Modifications non publiées')).toBeInTheDocument()

    const preview = screen.getByRole('region', {
      name: "Aperçu de la page d'accueil",
    })
    expect(
      [...preview.querySelectorAll('[data-preview-section]')].map((s) =>
        s.getAttribute('data-preview-section')
      )
    ).toEqual(['Slider', 'FeaturedProducts', 'Promotions'])

    await user.click(screen.getByRole('button', { name: 'Publier' }))
    await waitFor(() =>
      expect(callsTo(fetchMock, 'PUT /store/homepage')).toHaveLength(1)
    )
    expect(bodyOf(fetchMock).sections).toEqual([
      { type: 'Slider', isVisible: true },
      { type: 'FeaturedProducts', isVisible: true },
      { type: 'Promotions', isVisible: true },
      { type: 'NewArrivals', isVisible: false },
    ])
  })

  it('adds a slide from an image, with a button towards a category', async () => {
    signIn()
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/homepage')
    await screen.findByText('Page automatique')

    const file = new File(['jpeg'], 'ete.jpg', { type: 'image/jpeg' })
    const input =
      document.querySelector<HTMLInputElement>('input[type="file"]')!
    await user.upload(input, file)

    const slide = await screen.findByRole('listitem', {
      name: (_, element) =>
        element.textContent?.includes('Diapositive 1') ?? false,
    })
    expect(callsTo(fetchMock, 'POST /store/homepage/images')).toHaveLength(1)
    await user.type(
      within(slide).getByLabelText('Titre (facultatif)'),
      'Collection été'
    )
    await user.type(
      within(slide).getByLabelText('Texte du bouton (facultatif)'),
      'Voir les robes'
    )
    expect(within(slide).getByText('14 / 80 caractères')).toBeInTheDocument()
    await user.click(within(slide).getByRole('radio', { name: 'Au centre' }))
    await user.click(within(slide).getByRole('radio', { name: 'Bas' }))
    await user.selectOptions(
      within(slide).getByLabelText('Le bouton mène à'),
      'Category'
    )

    // The category is required before publishing.
    await user.click(screen.getByRole('button', { name: 'Publier' }))
    expect(
      await screen.findByText(
        'Complétez les liens des boutons avant de publier.'
      )
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, 'PUT /store/homepage')).toHaveLength(0)

    await user.selectOptions(within(slide).getByLabelText('Catégorie'), '4')
    await user.click(screen.getByRole('button', { name: 'Publier' }))

    await waitFor(() =>
      expect(callsTo(fetchMock, 'PUT /store/homepage')).toHaveLength(1)
    )
    expect(bodyOf(fetchMock).slides).toEqual([
      {
        imageId: 31,
        imageIds: [31],
        title: 'Collection été',
        text: null,
        buttonLabel: 'Voir les robes',
        linkType: 'Category',
        linkCategoryId: 4,
        linkProductId: null,
        textPosition: 'Center',
        imageFocus: 'Bottom',
      },
    ])
  })

  it('shows the server message next to the slide field', async () => {
    signIn()
    api(
      {
        ...automatic,
        isCustomized: true,
        publishedAt: '2026-12-20T10:00:00Z',
        slides: [
          {
            image: banner,
            images: [banner],
            title: 'Été',
            text: null,
            buttonLabel: null,
            textPosition: 'Left',
            imageFocus: 'Center',
            link: null,
          },
        ],
      },
      {
        'PUT /store/homepage': () =>
          problemResponse(400, {
            errors: {
              'slides[0].image': [
                'Cette image est introuvable : ajoutez-la à nouveau.',
              ],
            },
          }),
      }
    )
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/homepage')

    await user.clear(await screen.findByLabelText('Titre (facultatif)'))
    await user.click(screen.getByRole('button', { name: 'Publier' }))

    expect(
      await screen.findByText(
        'Cette image est introuvable : ajoutez-la à nouveau.'
      )
    ).toBeInTheDocument()
    expect(
      screen.getByText('Certaines informations sont à corriger.')
    ).toBeInTheDocument()
  })

  it('picks featured products in order and flags the inactive ones', async () => {
    signIn()
    const fetchMock = api()
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/homepage')

    await user.click(
      await screen.findByRole('button', { name: 'Ajouter des produits' })
    )
    const dialog = await screen.findByRole('dialog')
    await user.click(
      await within(dialog).findByRole('button', {
        name: 'Choisir Kaftan Medina',
      })
    )
    await user.click(
      within(dialog).getByRole('button', { name: 'Choisir Robe cachée' })
    )
    expect(
      within(dialog).getByRole('button', { name: 'Kaftan Medina déjà choisi' })
    ).toBeDisabled()
    await user.keyboard('{Escape}')

    const featured = screen.getByRole('list', { name: 'Produits vedettes' })
    expect(
      within(featured).getByText('Masqué (produit inactif)')
    ).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Monter Robe cachée' }))
    expect(
      screen.getByRole('heading', { name: 'Produits vedettes (2 / 12)' })
    ).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Publier' }))
    await waitFor(() =>
      expect(callsTo(fetchMock, 'PUT /store/homepage')).toHaveLength(1)
    )
    expect(bodyOf(fetchMock).featuredProductIds).toEqual([3, 2])
  })

  it('switches a customized shop back to the automatic page and keeps its page', async () => {
    signIn()
    const fetchMock = api({
      ...automatic,
      isCustomized: true,
      showsAutomaticPage: false,
      publishedAt: '2026-12-20T10:00:00Z',
    })
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/homepage')

    const toggle = await screen.findByRole('switch', {
      name: 'Afficher la page automatique',
    })
    expect(toggle).toHaveAttribute('aria-checked', 'false')
    await user.click(toggle)

    await waitFor(() => expect(toggle).toHaveAttribute('aria-checked', 'true'))
    const [call] = callsTo(fetchMock, 'PUT /store/homepage/automatic')
    expect(JSON.parse(String(call[1]?.body))).toEqual({ enabled: true })
    expect(screen.getByText('Page automatique en ligne')).toBeInTheDocument()
    expect(
      screen.getByText(/Votre page personnalisée est gardée/)
    ).toBeInTheDocument()
  })

  it('offers no switch before a first publication', async () => {
    signIn()
    api()
    renderRoutes(routes, '/dashboard/homepage')
    await screen.findByText('Page automatique')
    expect(
      screen.queryByRole('switch', { name: 'Afficher la page automatique' })
    ).not.toBeInTheDocument()
  })

  it('makes a collage of 3 photos, product photos included, in the chosen order', async () => {
    signIn()
    const fetchMock = api(
      {
        ...automatic,
        isCustomized: true,
        showsAutomaticPage: false,
        publishedAt: '2026-12-20T10:00:00Z',
        slides: [
          {
            image: banner,
            images: [banner],
            title: 'Bijoux',
            text: null,
            buttonLabel: null,
            textPosition: 'Center',
            imageFocus: 'Center',
            link: null,
          },
        ],
      },
      {
        'GET /products': () =>
          jsonResponse(
            list([
              product({
                id: 1,
                name: 'Bracelet',
                thumbnailUrl: '/media/p1.jpg',
              }),
              product({
                id: 2,
                name: 'Collier',
                thumbnailUrl: '/media/p2.jpg',
              }),
              product({ id: 3, name: 'Sans photo' }),
            ])
          ),
        'POST /store/homepage/images/from-product': ({ body }) => {
          const id = (body as { productId: number }).productId
          return jsonResponse({
            ...banner,
            id: 100 + id,
            url: `/media/c${id}.jpg`,
            thumbnailUrl: `/media/c${id}_t.jpg`,
          })
        },
      }
    )
    const user = userEvent.setup()
    renderRoutes(routes, '/dashboard/homepage')

    await user.click(await screen.findByRole('radio', { name: 'Collage de 3' }))
    // Two places are still empty: publishing waits for them.
    expect(
      screen.getByText('Choisissez 3 images pour le collage.')
    ).toBeInTheDocument()

    await user.click(
      screen.getByRole('button', {
        name: 'Choisir les images de la diapositive 1 (3)',
      })
    )
    const dialog = await screen.findByRole('dialog')
    expect(
      within(dialog).queryByRole('button', { name: 'Sans photo' })
    ).not.toBeInTheDocument()
    // The current image stays selected (1st); then two product photos.
    expect(
      within(dialog).getByRole('button', { name: 'Image 1 (1)' })
    ).toHaveAttribute('aria-pressed', 'true')
    await user.click(
      await within(dialog).findByRole('button', { name: 'Collier' })
    )
    await user.click(within(dialog).getByRole('button', { name: 'Bracelet' }))
    expect(
      within(dialog).getByText('3 images sélectionnées sur 3')
    ).toBeInTheDocument()
    await user.click(within(dialog).getByRole('button', { name: 'Valider' }))

    await waitFor(() =>
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    )
    expect(
      callsTo(fetchMock, 'POST /store/homepage/images/from-product')
    ).toHaveLength(2)
    expect(
      screen.queryByText('Choisissez 3 images pour le collage.')
    ).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Publier' }))
    await waitFor(() =>
      expect(callsTo(fetchMock, 'PUT /store/homepage')).toHaveLength(1)
    )
    expect(bodyOf(fetchMock).slides[0]).toMatchObject({
      imageId: 31,
      imageIds: [31, 102, 101],
    })
  })

  it('appears in the menu only with the themes permission', async () => {
    signIn(['themes.manage'])
    api()
    renderRoutes(routes, '/dashboard/homepage')
    expect(
      await screen.findByRole('link', { name: "Page d'accueil" })
    ).toHaveAttribute('href', '/dashboard/homepage')
  })

  it('moves items within the list only', () => {
    expect(moveItem([1, 2, 3], 2, -1)).toEqual([1, 3, 2])
    expect(moveItem([1, 2, 3], 0, -1)).toEqual([1, 2, 3])
    expect(moveItem([1, 2, 3], 2, 1)).toEqual([1, 2, 3])
  })

  it('sends a link only with a button', () => {
    const draft = draftFrom({
      ...automatic,
      slides: [
        {
          image: banner,
          images: [banner],
          title: '  Été ',
          text: '',
          buttonLabel: ' ',
          link: { type: 'Category', categoryId: 4, productId: null },
          textPosition: 'Right',
          imageFocus: 'Bottom',
        },
      ],
    })
    expect(toSaveInput(draft).slides[0]).toEqual({
      imageId: 31,
      imageIds: [31],
      title: 'Été',
      text: null,
      buttonLabel: null,
      linkType: null,
      linkCategoryId: null,
      linkProductId: null,
      textPosition: 'Right',
      imageFocus: 'Bottom',
    })
  })
})

// ─── Storefront ──────────────────────────────────────────────────────────────

const shop: StorefrontInfo = {
  name: 'Fashion Store',
  subdomain: 'fashion',
  description: 'Vêtements de saison',
  logoUrl: null,
  phone: null,
  email: null,
  address: null,
  currency: 'TND',
}

function item(
  overrides: Partial<PublicProductListItem> = {}
): PublicProductListItem {
  return {
    id: 1,
    name: 'Chemise en lin',
    shortDescription: null,
    price: 89.9,
    promoPrice: null,
    categoryId: null,
    categoryName: null,
    imageUrl: null,
    inStock: true,
    hasVariants: false,
    ...overrides,
  }
}

function storefront(homepage: PublicHomepage) {
  return fakeApi({
    'GET /storefront': () => jsonResponse(shop),
    'GET /storefront/homepage': () => jsonResponse(homepage),
    'GET /storefront/categories': () => jsonResponse([]),
    'GET /storefront/products': () =>
      jsonResponse({
        items: [item()],
        page: 1,
        pageSize: 8,
        total: 1,
        totalPages: 1,
      }),
  })
}

describe('storefront home page', () => {
  beforeEach(() => {
    setCurrentShop('fashion')
    resetCustomerSessionForTests({ status: 'anonymous' })
  })
  afterEach(() => setCurrentShop(null))

  it('shows the merchant sections in their order, with their slides', async () => {
    storefront({
      sections: ['FeaturedProducts', 'Slider', 'NewArrivals'],
      slides: [
        {
          imageUrl: '/media/stores/7/homepage/a.jpg',
          width: 1920,
          height: 800,
          title: 'Collection été',
          text: 'Lin et coton',
          buttonLabel: 'Voir les robes',
          link: { type: 'Category', categoryId: 4, productId: null },
          textPosition: 'Center',
        },
      ],
      featuredProducts: [item({ id: 9, name: 'Kaftan Medina' })],
    })

    renderRoutes(storefrontRoutes, '/')

    const title = await screen.findByRole('heading', {
      level: 1,
      name: 'Collection été',
    })
    // Placed where the merchant chose; a long word wraps instead of overflowing.
    expect(title.closest('[data-text-position]')).toHaveAttribute(
      'data-text-position',
      'Center'
    )
    expect(title).toHaveClass('max-w-full', 'break-words', 'line-clamp-3')
    expect(
      screen.getByRole('link', { name: 'Voir les robes' })
    ).toHaveAttribute('href', '/products?categoryId=4')
    const headings = (await screen.findAllByRole('heading', { level: 2 })).map(
      (h) => h.textContent
    )
    expect(headings.slice(0, 2)).toEqual(['Produits vedettes', 'Nouveautés'])
    expect(
      screen.queryByRole('heading', { name: 'Promotions' })
    ).not.toBeInTheDocument()
    expect(screen.getByText('Kaftan Medina')).toBeInTheDocument()
  })

  it('shows a collage slide as its images side by side', async () => {
    storefront({
      sections: ['Slider'],
      slides: [
        {
          imageUrl: '/media/a.jpg',
          images: [
            { url: '/media/a.jpg', width: 600, height: 600 },
            { url: '/media/b.jpg', width: 600, height: 600 },
            { url: '/media/c.jpg', width: 600, height: 600 },
          ],
          width: 600,
          height: 600,
          title: null,
          text: null,
          buttonLabel: null,
          link: null,
          textPosition: 'Left',
          imageFocus: 'Top',
        },
      ],
      featuredProducts: [],
    })

    renderRoutes(storefrontRoutes, '/')

    expect(await screen.findByAltText('Bannière 1, image 3')).toHaveStyle({
      objectPosition: 'center top',
    })
    expect(screen.getAllByAltText(/^Bannière 1, image/)).toHaveLength(3)
  })

  it('keeps the automatic banner when the merchant has no slide', async () => {
    storefront({
      sections: ['Slider', 'NewArrivals'],
      slides: [],
      featuredProducts: [],
    })

    renderRoutes(storefrontRoutes, '/')

    expect(
      await screen.findByRole('heading', { level: 1, name: 'Fashion Store' })
    ).toBeInTheDocument()
    expect(
      screen.queryByRole('heading', { name: 'Produits vedettes' })
    ).not.toBeInTheDocument()
  })
})
