using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Exceptions;

namespace CleanArchitecture.Domain.UnitTests.Entities;

public class HomepageTests
{
    private static HomepageImage Image() =>
        HomepageImage.Create("stores/1/homepage/a.jpg", "stores/1/homepage/a_thumb.jpg", "image/jpeg", 1920, 800, 1000, "été.jpg");

    [Test]
    public void A_slide_keeps_trimmed_texts_and_its_link()
    {
        var slide = HomepageSlide.Create(0, Image(), "  Collection été ", "", " Voir ", HomepageLinkType.Category, 4, null);

        slide.ShouldSatisfyAllConditions(
            s => s.Title.ShouldBe("Collection été"),
            s => s.Text.ShouldBeNull(),
            s => s.ButtonLabel.ShouldBe("Voir"),
            s => s.LinkType.ShouldBe(HomepageLinkType.Category),
            s => s.LinkCategoryId.ShouldBe(4));
    }

    [Test]
    public void A_slide_keeps_its_text_position_left_by_default()
    {
        HomepageSlide.Create(0, Image(), "Été", null, null, null, null, null).TextPosition.ShouldBe(HomepageTextPosition.Left);
        HomepageSlide.Create(0, Image(), "Été", null, null, null, null, null, HomepageTextPosition.Center)
            .TextPosition.ShouldBe(HomepageTextPosition.Center);
        Should.Throw<DomainException>(() =>
            HomepageSlide.Create(0, Image(), "Été", null, null, null, null, null, (HomepageTextPosition)42));
        HomepageSlide.Create(0, Image(), "Été", null, null, null, null, null).ImageFocus.ShouldBe(HomepageImageFocus.Center);
        HomepageSlide.Create(0, Image(), "Été", null, null, null, null, null, HomepageTextPosition.Left, HomepageImageFocus.Bottom)
            .ImageFocus.ShouldBe(HomepageImageFocus.Bottom);
        Should.Throw<DomainException>(() =>
            HomepageSlide.Create(0, Image(), "Été", null, null, null, null, null, HomepageTextPosition.Left, (HomepageImageFocus)9));
    }

    [Test]
    public void A_collage_has_two_or_three_different_images_in_order()
    {
        var first = Image();
        var second = Image();
        var third = Image();

        var collage = HomepageSlide.Create(0, [first, second, third], null, null, null, null, null, null);

        collage.ImagesInOrder().ShouldBe(new[] { first, second, third });
        HomepageSlide.Create(0, Image(), null, null, null, null, null, null).ImagesInOrder().Count.ShouldBe(1);
        Should.Throw<DomainException>(() => HomepageSlide.Create(0, [first, first], null, null, null, null, null, null));
        Should.Throw<DomainException>(() => HomepageSlide.Create(0, [first, second, third, Image()], null, null, null, null, null, null));
        Should.Throw<DomainException>(() => HomepageSlide.Create(0, Array.Empty<HomepageImage>(), null, null, null, null, null, null));
    }

    [Test]
    public void A_slide_without_button_has_no_link()
    {
        HomepageSlide.Create(0, Image(), null, null, null, null, null, null).LinkType.ShouldBeNull();
        Should.Throw<DomainException>(() => HomepageSlide.Create(0, Image(), null, null, " ", HomepageLinkType.Catalogue, null, null));
    }

    [TestCase(null, null, null)]
    [TestCase(HomepageLinkType.Category, null, null)]
    [TestCase(HomepageLinkType.Category, 4, 7)]
    [TestCase(HomepageLinkType.Product, null, null)]
    [TestCase(HomepageLinkType.Catalogue, 4, null)]
    [TestCase(HomepageLinkType.Promotions, null, 7)]
    public void A_button_needs_exactly_the_destination_of_its_kind(HomepageLinkType? type, int? categoryId, int? productId)
    {
        Should.Throw<DomainException>(() => HomepageSlide.Create(0, Image(), null, null, "Voir", type, categoryId, productId));
    }

    [Test]
    public void Texts_longer_than_the_limits_are_refused()
    {
        Should.Throw<DomainException>(() => HomepageSlide.Create(0, Image(), new string('a', 81), null, null, null, null, null));
        Should.Throw<DomainException>(() => HomepageSlide.Create(0, Image(), null, new string('a', 201), null, null, null, null));
        Should.Throw<DomainException>(() => HomepageSlide.Create(0, Image(), null, null, new string('a', 31), HomepageLinkType.Catalogue, null, null));
    }

    [Test]
    public void Only_the_editable_sections_can_be_placed()
    {
        HomepageSection.Create(HomepageSectionType.NewArrivals, 3, isVisible: false).IsVisible.ShouldBeFalse();
        Should.Throw<DomainException>(() => HomepageSection.Create(HomepageSectionType.CategoryShowcase, 0, true));
        Should.Throw<DomainException>(() => HomepageSection.Create(HomepageSectionType.Slider, -1, true));
    }

    [Test]
    public void An_uploaded_file_name_is_kept_for_display_only()
    {
        HomepageImage.Create("k", "t", "image/png", 10, 10, 1, "../../secret/bannière.png").OriginalFileName.ShouldBe("bannière.png");
    }
}
