using System.Globalization;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Orders;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CleanArchitecture.Infrastructure.Documents;

/// <summary>
/// The "Bon de commande" PDF (D31), drawn with QuestPDF (Community license: free for organisations under
/// 1 M USD of yearly revenue). A4, French, amounts with 3 decimals in TND. Not an invoice: no number, no VAT,
/// no legal mentions — the footer says so on every page.
/// </summary>
public sealed class QuestPdfOrderReceiptRenderer : IOrderReceiptRenderer
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private const string Ink = "#1F2937";
    private const string Muted = "#6B7280";
    private const string Line = "#E5E7EB";
    private const string Soft = "#F9FAFB";

    static QuestPdfOrderReceiptRenderer()
    {
        // Set once for the process, before the first document (decision D31).
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private static string Money(decimal amount) => amount.ToString("N3", French) + " TND";

    public byte[] Render(OrderReceipt receipt) =>
        Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.6f, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(text => text.FontSize(9.5f).FontColor(Ink));

                page.Header().Element(header => Header(header, receipt));
                page.Content().PaddingVertical(14).Element(content => Content(content, receipt));
                page.Footer().Element(footer => Footer(footer, receipt));
            });
        })
        .WithMetadata(new DocumentMetadata
        {
            Title = $"Bon de commande {receipt.Reference}",
            Author = receipt.ShopName,
            Creator = "TUNIshop",
        })
        .GeneratePdf();

    private static void Header(IContainer container, OrderReceipt receipt)
    {
        container.BorderBottom(1).BorderColor(Line).PaddingBottom(10).Row(row =>
        {
            row.RelativeItem().Column(shop =>
            {
                shop.Item().Text(receipt.ShopName).FontSize(16).SemiBold();
                foreach (var line in new[] { receipt.ShopAddress, receipt.ShopPhone, receipt.ShopEmail })
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        shop.Item().Text(line).FontColor(Muted);
                    }
                }
            });

            row.ConstantItem(190).AlignRight().Column(title =>
            {
                title.Item().AlignRight().Text("BON DE COMMANDE").FontSize(13).SemiBold().LetterSpacing(0.05f);
                title.Item().AlignRight().Text($"Commande {receipt.Reference}").SemiBold();
                title.Item().AlignRight().Text($"Passée le {receipt.PlacedAt.ToString("dd/MM/yyyy 'à' HH:mm", French)}").FontColor(Muted);
                title.Item().AlignRight().Text($"Statut : {receipt.StatusLabel}").FontColor(Muted);
            });
        });
    }

    private static void Content(IContainer container, OrderReceipt receipt)
    {
        container.Column(column =>
        {
            column.Spacing(14);

            column.Item().Row(row =>
            {
                row.Spacing(12);
                row.RelativeItem().Element(box => InfoBox(box, "Client",
                [
                    receipt.CustomerName,
                    receipt.CustomerEmail,
                    receipt.CustomerPhone,
                ]));
                row.RelativeItem().Element(box => InfoBox(box, "Livraison",
                [
                    receipt.ShippingFullName,
                    receipt.ShippingStreet,
                    string.IsNullOrWhiteSpace(receipt.ShippingPostalCode)
                        ? $"{receipt.ShippingCity}, {receipt.ShippingGovernorate}"
                        : $"{receipt.ShippingPostalCode} {receipt.ShippingCity}, {receipt.ShippingGovernorate}",
                    $"Tél. {receipt.ShippingPhone}",
                    string.IsNullOrWhiteSpace(receipt.DeliveryEstimatedDelay)
                        ? receipt.DeliveryMethodName
                        : $"{receipt.DeliveryMethodName} ({receipt.DeliveryEstimatedDelay})",
                ]));
            });

            column.Item().Element(table => Lines(table, receipt));
            column.Item().AlignRight().Width(240).Element(totals => Totals(totals, receipt));

            column.Item().Background(Soft).Border(1).BorderColor(Line).Padding(8).Column(payment =>
            {
                payment.Item().Text(text =>
                {
                    text.Span("Mode de paiement : ").SemiBold();
                    text.Span(receipt.PaymentMethodLabel);
                });
                payment.Item().Text(text =>
                {
                    text.Span("Paiement : ").SemiBold();
                    text.Span(receipt.PaymentStatusLabel);
                });
            });

            if (!string.IsNullOrWhiteSpace(receipt.CustomerNote))
            {
                column.Item().Column(note =>
                {
                    note.Item().Text("Message du client").SemiBold();
                    note.Item().Text(receipt.CustomerNote).FontColor(Muted);
                });
            }
        });
    }

    private static void InfoBox(IContainer container, string title, IEnumerable<string?> lines)
    {
        container.Border(1).BorderColor(Line).Padding(8).Column(column =>
        {
            column.Spacing(1);
            column.Item().PaddingBottom(3).Text(title.ToUpperInvariant()).FontSize(8).SemiBold().FontColor(Muted).LetterSpacing(0.05f);
            foreach (var line in lines.Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                column.Item().Text(line!);
            }
        });
    }

    private static void Lines(IContainer container, OrderReceipt receipt)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(5);
                columns.RelativeColumn(2);
                columns.ConstantColumn(40);
                columns.RelativeColumn(2);
                columns.RelativeColumn(2);
            });

            table.Header(header =>
            {
                static IContainer Head(IContainer cell) =>
                    cell.Background(Soft).BorderBottom(1).BorderColor(Line).PaddingVertical(5).PaddingHorizontal(4);

                header.Cell().Element(Head).Text("Article").SemiBold();
                header.Cell().Element(Head).Text("Référence").SemiBold();
                header.Cell().Element(Head).AlignRight().Text("Qté").SemiBold();
                header.Cell().Element(Head).AlignRight().Text("Prix unitaire").SemiBold();
                header.Cell().Element(Head).AlignRight().Text("Total").SemiBold();
            });

            static IContainer Cell(IContainer cell) =>
                cell.BorderBottom(1).BorderColor(Line).PaddingVertical(5).PaddingHorizontal(4);

            foreach (var line in receipt.Lines)
            {
                table.Cell().Element(Cell).Column(name =>
                {
                    name.Item().Text(line.ProductName);
                    if (!string.IsNullOrWhiteSpace(line.VariantLabel))
                    {
                        name.Item().Text(line.VariantLabel).FontSize(8.5f).FontColor(Muted);
                    }
                });
                table.Cell().Element(Cell).Text(line.Sku).FontColor(Muted);
                table.Cell().Element(Cell).AlignRight().Text(line.Quantity.ToString(CultureInfo.InvariantCulture));
                table.Cell().Element(Cell).AlignRight().Text(Money(line.UnitPrice));
                table.Cell().Element(Cell).AlignRight().Text(Money(line.LineTotal));
            }
        });
    }

    private static void Totals(IContainer container, OrderReceipt receipt)
    {
        container.Column(column =>
        {
            column.Spacing(3);

            void Amount(string label, string value, bool strong = false)
            {
                column.Item().Row(row =>
                {
                    var left = row.RelativeItem().Text(label);
                    var right = row.AutoItem().Text(value);
                    if (strong)
                    {
                        left.SemiBold().FontSize(11);
                        right.SemiBold().FontSize(11);
                    }
                });
            }

            Amount("Sous-total", Money(receipt.Subtotal));
            if (receipt.Discount > 0)
            {
                Amount(receipt.CouponCode is null ? "Remise" : $"Remise ({receipt.CouponCode})", "− " + Money(receipt.Discount));
            }

            Amount("Livraison", receipt.DeliveryFee == 0 ? "Gratuite" : Money(receipt.DeliveryFee));
            column.Item().PaddingTop(2).LineHorizontal(1).LineColor(Line);
            Amount("Total", Money(receipt.Total), strong: true);
        });
    }

    private static void Footer(IContainer container, OrderReceipt receipt)
    {
        container.BorderTop(1).BorderColor(Line).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text(OrderReceipt.NotAnInvoiceNotice).FontSize(8).FontColor(Muted);
                column.Item().Text($"Imprimé le {receipt.PrintedAt.ToString("dd/MM/yyyy 'à' HH:mm", French)}").FontSize(8).FontColor(Muted);
            });
            row.AutoItem().AlignBottom().Text(text =>
            {
                text.DefaultTextStyle(style => style.FontSize(8).FontColor(Muted));
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        });
    }
}
