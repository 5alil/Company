namespace Workflow.ArchitectureTests;

/// <summary>What the scan behind <c>engine_source_names_no_host</c> finds and what it lets through.</summary>
public class HostWordsTests
{
    [Theory]
    [InlineData("public sealed class SalesOrder", "SalesOrder")]
    [InlineData("var id = command.OrderId;", "OrderId")]
    [InlineData("private readonly IInventoryReader _reader;", "IInventoryReader")]
    [InlineData("// one line for each of the orders", "orders")]
    [InlineData("foreach (var warehouse in Warehouses)", "warehouse", "Warehouses")]
    [InlineData("consumer.Subscribe(\"sales.orders.v1\");", "sales", "orders")]
    [InlineData("\"permission\": \"Sales.Orders.Approve\"", "Sales", "Orders")]
    [InlineData("SELECT * FROM SALES.ORDER_LINES", "SALES", "ORDER_LINES")]
    [InlineData("the customer waits for the invoice", "customer", "invoice")]
    [InlineData("int paymentCount, invoiceNumber;", "paymentCount", "invoiceNumber")]
    [InlineData("Inventories and Payments", "Inventories", "Payments")]
    public void A_word_of_another_system_is_found_in_any_form(string text, params string[] found) =>
        Assert.Equal(found, HostWords.In(text));

    [Theory]
    [InlineData("public int Order { get; }")]
    [InlineData("\"order\": 1")]
    [InlineData("ORDER BY DUE_AT FETCH FIRST :batch ROWS ONLY")]
    [InlineData("transitions.OrderBy(t => t.Order).ThenBy(t => t.Code)")]
    [InlineData("codes.Order(StringComparer.Ordinal).OrderDescending()")]
    [InlineData("history is ordered by SEQ; an out-of-order arrival is discarded")]
    [InlineData("IOrderedEnumerable<Step> Reordered(IEnumerable<Step> steps)")]
    [InlineData("Workflow.Cases.Read, workflow.tasks.v1, case.businessKey")]
    public void The_engine_keeps_its_own_words(string text) =>
        Assert.Empty(HostWords.In(text));

    [Theory]
    [InlineData("Workflow.Api/Program.cs", true)]
    [InlineData("Workflow.Api/appsettings.json", true)]
    [InlineData("Workflow.Domain/Definitions/Examples.cs", true)]
    [InlineData("Workflow.Api/bin/Debug/net10.0/Workflow.Api.dll", false)]
    [InlineData("Workflow.Api/obj/project.assets.json", false)]
    [InlineData("Workflow.Contracts/Examples/purchase-approval.json", false)]
    [InlineData("Workflow.Api/docs/integration.md", false)]
    [InlineData(@"Workflow.Api\Docs\integration.md", false)]
    public void Only_examples_documents_and_build_output_are_left_out(string relativePath, bool scanned) =>
        Assert.Equal(scanned, HostWords.IsScanned(relativePath));
}
