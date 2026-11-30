using System.Globalization;
using System.Net;
using System.Text;
using ModelGuard.Models;

namespace ModelGuard.Services;

/// <summary>Facts included in a dated self-check report.</summary>
public sealed record ReportInput(string ModelTitle, string ModelPath, string User, DateTimeOffset CreatedAt,
    string ScopeSummary, IReadOnlyList<RuleSummary> Rules, IReadOnlyList<ModelIssue> Issues,
    IReadOnlyList<string> SettingsSources, string? MmiTarget, IReadOnlyList<DeliveryCheckResult>? Delivery);

/// <summary>Creates a standalone printable self-check report.</summary>
public static class SelfCheckReport
{
    public const int MaxIssuesPerRule = 500;

    public static string Html(ReportInput input)
    {
        var html = new StringBuilder("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><title>Self-check report</title><style>body{font-family:Arial,sans-serif;margin:2em;color:#222}table{border-collapse:collapse;width:100%;table-layout:fixed}th,td{border:1px solid #bbb;padding:.4em;text-align:left;overflow-wrap:anywhere}tr{page-break-inside:avoid}.Pass{background:#e4f3e4}.Warn{background:#fff3cd}.Fail{background:#fbe0e0}.Skipped{background:#eee}.footer{margin-top:2em;font-size:.85em}@media print{body{margin:0}thead{display:table-header-group}tr{page-break-inside:avoid}}</style></head><body>\n<h1>Self-check report (egenkontroll)</h1>\n");
        static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
        static string N(long n) => n.ToString(CultureInfo.InvariantCulture);
        void Paragraph(string text) => html.Append("<p>").Append(E(text)).Append("</p>\n");
        void Row(IEnumerable<string> cells, string tag = "td")
        {
            html.Append("<tr>");
            foreach (string cell in cells) html.Append('<').Append(tag).Append('>').Append(E(cell)).Append("</").Append(tag).Append('>');
            html.Append("</tr>\n");
        }
        void Table(params string[] headers) { html.Append("<table><thead>"); Row(headers, "th"); html.Append("</thead><tbody>\n"); }
        void EndTable() => html.Append("</tbody></table>\n");
        Paragraph("Model: " + input.ModelTitle); Paragraph("File: " + input.ModelPath);
        Paragraph("Date: " + input.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)); Paragraph("Checked by: " + input.User);
        html.Append("<h2>Scope</h2>\n"); Paragraph(input.ScopeSummary);
        html.Append("<ul>");
        foreach (string source in input.SettingsSources) html.Append("<li>").Append(E(source)).Append("</li>");
        html.Append("</ul>\n");
        if (!string.IsNullOrWhiteSpace(input.MmiTarget)) Paragraph("MMI delivery target: " + input.MmiTarget);
        html.Append("<h2>Summary</h2>\n"); Table("Rule", "Checked", "Open", "OK", "Note");
        foreach (var rule in input.Rules)
        {
            long open = input.Issues.Where(i => i.RuleName == rule.RuleName).Sum(i => i.IsCategoryIssue || i.IsUnverified ? (long)i.ElementCount : 1);
            // Passing elements when the rule lists them: one element can have several issues (a room without name and number).
            long ok = rule.Checked.Count > 0 ? CheckedElement.Passing(rule, input.Issues) : Math.Max(0, rule.ElementsChecked - open);
            string passed = rule.ElementsChecked == 0 ? "-" : N(ok) + " (" + Math.Round(100.0 * ok / rule.ElementsChecked).ToString(CultureInfo.InvariantCulture) + "%)";
            Row(new[] { rule.RuleName, N(rule.ElementsChecked), N(open), passed, rule.Note });
        }
        EndTable();
        if (input.Delivery != null)
        {
            html.Append("<h2>Before delivery</h2>\n"); Table("Check", "Result", "Detail", "Reference");
            foreach (var delivery in input.Delivery)
            {
                html.Append("<tr class=\"").Append(delivery.Status.ToString()).Append("\">");
                foreach (string cell in new[] { delivery.Check, delivery.Status.ToString(), delivery.Detail, delivery.Reference })
                    html.Append("<td>").Append(E(cell)).Append("</td>");
                html.Append("</tr>\n");
            }
            EndTable();
        }
        html.Append("<h2>Open issues</h2>\n");
        if (input.Issues.Count == 0) Paragraph("No open issues.");
        foreach (var group in input.Issues.GroupBy(i => i.RuleName, StringComparer.Ordinal))
        {
            html.Append("<h3>").Append(E(group.Key)).Append(" (").Append(N(group.Count())).Append(")</h3>\n");
            Table("Category", "Element", "ID", "Parameter", "Current value", "Issue");
            foreach (var issue in group.OrderBy(i => i.Category, StringComparer.Ordinal).ThenBy(i => i.ElementName, StringComparer.Ordinal).Take(MaxIssuesPerRule))
                Row(new[] { issue.Category, issue.ElementName, issue.ElementIdText, issue.ParameterName, issue.CurrentValue, issue.Description });
            EndTable();
            if (group.Count() > MaxIssuesPerRule) Paragraph("... and " + N(group.Count() - MaxIssuesPerRule) + " more. Export CSV for the full list.");
        }
        html.Append("<p class=\"footer\">Generated by ModelGuard. Self-check documented with date as required by BEP 13.1.</p>\n</body></html>");
        return html.ToString();
    }

    public static string SuggestedFileName(string modelTitle, DateTimeOffset date)
    {
        string title = string.IsNullOrEmpty(modelTitle) ? "model" : modelTitle;
        title = new string(title.Select(c => c < 32 || "<>:\"/\\|?* ".Contains(c) ? '_' : c).ToArray());
        return title + "_egenkontroll_" + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".html";
    }
}
