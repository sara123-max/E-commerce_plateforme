using CleanArchitecture.Application.Features.Orders;

namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>Draws the "Bon de commande" PDF of an order (D31). Implemented with QuestPDF in Infrastructure.</summary>
public interface IOrderReceiptRenderer
{
    byte[] Render(OrderReceipt receipt);
}
