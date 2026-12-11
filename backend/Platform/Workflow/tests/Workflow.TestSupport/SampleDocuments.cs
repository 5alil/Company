namespace Workflow.TestSupport;

/// <summary>Definition documents the tests of every layer share.</summary>
public static class SampleDocuments
{
    /// <summary>A purchase: big amounts go to a manager first, then finance approves, a client system records it.</summary>
    public const string Purchase = """
        {
          "schemaVersion": 1,
          "key": "buying.purchase",
          "owner": "buying",
          "name": { "en": "Purchase", "ar": "شراء" },
          "variables": {
            "amount": { "type": "number", "required": true, "min": 0 },
            "note": { "type": "string", "maxLength": 20 },
            "rounds": { "type": "number" },
            "secret": { "type": "string", "sensitive": true },
            "record": { "type": "object" }
          },
          "reasonLists": { "REJECT": [ { "code": "BUDGET", "name": { "en": "Budget", "ar": "الميزانية" } } ] },
          "steps": [
            { "code": "START", "kind": "start", "name": { "en": "Start", "ar": "البداية" } },
            { "code": "ROUTE", "kind": "route", "name": { "en": "Route", "ar": "توجيه" } },
            { "code": "MANAGER", "kind": "task", "name": { "en": "Manager", "ar": "المدير" },
              "task": { "title": { "en": "Approve {vars.amount}", "ar": "اعتماد {vars.amount}" }, "actors": { "groups": ["MANAGERS"] }, "sla": "P2D" } },
            { "code": "FINANCE", "kind": "task", "name": { "en": "Finance", "ar": "المالية" },
              "task": { "title": { "en": "Pay", "ar": "صرف" }, "actors": { "groups": ["FINANCE"] }, "holderOnly": true } },
            { "code": "RECORD", "kind": "job", "name": { "en": "Record", "ar": "تسجيل" },
              "job": { "type": "buying.record-approval", "input": { "amount": { "$": "vars.amount" } }, "resultInto": "record" } },
            { "code": "APPROVED", "kind": "end", "name": { "en": "Approved", "ar": "معتمد" }, "outcome": "APPROVED" },
            { "code": "REJECTED", "kind": "end", "name": { "en": "Rejected", "ar": "مرفوض" }, "outcome": "REJECTED" }
          ],
          "transitions": [
            { "code": "BEGIN", "from": "START", "to": "ROUTE", "trigger": "automatic", "order": 1 },
            { "code": "BIG", "from": "ROUTE", "to": "MANAGER", "trigger": "automatic", "order": 1,
              "condition": { "field": "vars.amount", "op": "gt", "value": 1000 } },
            { "code": "SMALL", "from": "ROUTE", "to": "FINANCE", "trigger": "automatic", "order": 2 },
            { "code": "APPROVE", "from": "MANAGER", "to": "FINANCE", "trigger": "manual", "order": 1,
              "name": { "en": "Approve", "ar": "اعتماد" }, "rights": { "notStarter": true },
              "form": [ { "key": "note", "label": { "en": "Note", "ar": "ملاحظة" }, "type": "text" },
                        { "key": "secret", "label": { "en": "Secret", "ar": "سري" }, "type": "text" } ],
              "effects": [ { "do": "increment", "variable": "rounds" } ] },
            { "code": "REJECT", "from": "MANAGER", "to": "REJECTED", "trigger": "manual", "order": 2,
              "name": { "en": "Reject", "ar": "رفض" }, "requiresComment": true, "requiresReason": true, "reasonList": "REJECT" },
            { "code": "APPROVE", "from": "FINANCE", "to": "RECORD", "trigger": "manual", "order": 1,
              "name": { "en": "Approve", "ar": "اعتماد" }, "rights": { "notActorOf": ["MANAGER"] } },
            { "code": "RECORDED", "from": "RECORD", "to": "APPROVED", "trigger": "jobCompleted", "order": 1 },
            { "code": "FAILED", "from": "RECORD", "to": "REJECTED", "trigger": "jobFailed", "order": 2 }
          ]
        }
        """;

    /// <summary>
    /// A delivery: a packer packs, then the case waits for the carrier's message; three days without it and the
    /// parcel is lost. A message can open the case, one is kept when it comes early, one is refused.
    /// </summary>
    public const string Delivery = """
        {
          "schemaVersion": 1,
          "key": "shipping.delivery",
          "owner": "shipping",
          "name": { "en": "Delivery", "ar": "توصيل" },
          "variables": {
            "address": { "type": "string", "required": true },
            "tracking": { "type": "string" }
          },
          "messages": [
            { "name": "order-placed", "payload": { "address": { "type": "string", "required": true } },
              "starts": { "variables": { "address": { "$": "message.address" } } } },
            { "name": "parcel-collected", "payload": { "tracking": { "type": "string", "required": true } },
              "whenNotAwaited": "keep", "keepFor": "P1D" },
            { "name": "order-cancelled" }
          ],
          "steps": [
            { "code": "START", "kind": "start", "name": { "en": "Start", "ar": "البداية" } },
            { "code": "PACK", "kind": "task", "name": { "en": "Pack", "ar": "تجهيز" },
              "task": { "title": { "en": "Pack the parcel", "ar": "تجهيز الطرد" }, "actors": { "groups": ["PACKERS"] }, "sla": "PT4H" } },
            { "code": "TRANSIT", "kind": "wait", "name": { "en": "In transit", "ar": "في الطريق" } },
            { "code": "DELIVERED", "kind": "end", "name": { "en": "Delivered", "ar": "تم التوصيل" }, "outcome": "DELIVERED" },
            { "code": "LOST", "kind": "end", "name": { "en": "Lost", "ar": "مفقود" }, "outcome": "LOST" },
            { "code": "CANCELLED", "kind": "end", "name": { "en": "Cancelled", "ar": "ملغي" }, "outcome": "CANCELLED" }
          ],
          "transitions": [
            { "code": "BEGIN", "from": "START", "to": "PACK", "trigger": "automatic", "order": 1 },
            { "code": "PACKED", "from": "PACK", "to": "TRANSIT", "trigger": "manual", "order": 1, "name": { "en": "Packed", "ar": "تم التجهيز" } },
            { "code": "COLLECTED", "from": "TRANSIT", "to": "DELIVERED", "trigger": "message", "order": 1, "message": "parcel-collected",
              "effects": [ { "do": "setVariables", "set": { "tracking": { "$": "message.tracking" } } } ] },
            { "code": "CANCEL", "from": "TRANSIT", "to": "CANCELLED", "trigger": "message", "order": 2, "message": "order-cancelled" },
            { "code": "TIMEOUT", "from": "TRANSIT", "to": "LOST", "trigger": "timer", "order": 3, "wait": "P3D" }
          ]
        }
        """;

    /// <summary>
    /// A review: finance and legal look at a purchase at the same time; one rejection ends both. An approved one
    /// goes to the vendor check, a case of its own on <see cref="VendorCheck"/>.
    /// </summary>
    public const string Review = """
        {
          "schemaVersion": 1,
          "key": "buying.review",
          "owner": "buying",
          "name": { "en": "Review", "ar": "مراجعة" },
          "variables": {
            "vendor": { "type": "string", "required": true },
            "finNote": { "type": "string" }
          },
          "steps": [
            { "code": "START", "kind": "start", "name": { "en": "Start", "ar": "البداية" } },
            { "code": "REVIEWS", "kind": "fork", "name": { "en": "Reviews", "ar": "المراجعات" },
              "branches": [ { "code": "FINANCE", "start": "FIN_REVIEW", "outputs": ["finNote"] },
                            { "code": "LEGAL", "start": "LEGAL_REVIEW" } ],
              "join": "all", "endEarlyOn": ["REJECTED"] },
            { "code": "FIN_REVIEW", "kind": "task", "name": { "en": "Finance review", "ar": "مراجعة المالية" },
              "task": { "title": { "en": "Finance review", "ar": "مراجعة المالية" }, "actors": { "groups": ["FINANCE"] } } },
            { "code": "FIN_OK", "kind": "end", "name": { "en": "Finance agreed", "ar": "وافقت المالية" }, "outcome": "APPROVED" },
            { "code": "FIN_NO", "kind": "end", "name": { "en": "Finance refused", "ar": "رفضت المالية" }, "outcome": "REJECTED" },
            { "code": "LEGAL_REVIEW", "kind": "task", "name": { "en": "Legal review", "ar": "مراجعة قانونية" },
              "task": { "title": { "en": "Legal review", "ar": "مراجعة قانونية" }, "actors": { "groups": ["LEGAL"] } } },
            { "code": "LEGAL_OK", "kind": "end", "name": { "en": "Legal agreed", "ar": "وافق القانوني" }, "outcome": "APPROVED" },
            { "code": "LEGAL_NO", "kind": "end", "name": { "en": "Legal refused", "ar": "رفض القانوني" }, "outcome": "REJECTED" },
            { "code": "DECIDE", "kind": "route", "name": { "en": "Decide", "ar": "قرار" } },
            { "code": "VENDOR", "kind": "call", "name": { "en": "Vendor check", "ar": "فحص المورد" },
              "call": { "definition": "buying.vendor-check", "input": { "vendor": { "$": "vars.vendor" } }, "outputs": ["score"] } },
            { "code": "DONE", "kind": "end", "name": { "en": "Done", "ar": "تم" }, "outcome": "APPROVED" },
            { "code": "REFUSED", "kind": "end", "name": { "en": "Refused", "ar": "مرفوض" }, "outcome": "REJECTED" }
          ],
          "transitions": [
            { "code": "BEGIN", "from": "START", "to": "REVIEWS", "trigger": "automatic", "order": 1 },
            { "code": "JOINED", "from": "REVIEWS", "to": "DECIDE", "trigger": "joined", "order": 1 },
            { "code": "STALLED", "from": "REVIEWS", "to": "REFUSED", "trigger": "timer", "order": 2, "wait": "P14D" },
            { "code": "FIN_APPROVE", "from": "FIN_REVIEW", "to": "FIN_OK", "trigger": "manual", "order": 1, "name": { "en": "Approve", "ar": "اعتماد" },
              "form": [ { "key": "finNote", "label": { "en": "Note", "ar": "ملاحظة" }, "type": "text" } ] },
            { "code": "FIN_REJECT", "from": "FIN_REVIEW", "to": "FIN_NO", "trigger": "manual", "order": 2, "name": { "en": "Reject", "ar": "رفض" } },
            { "code": "LEGAL_APPROVE", "from": "LEGAL_REVIEW", "to": "LEGAL_OK", "trigger": "manual", "order": 1, "name": { "en": "Approve", "ar": "اعتماد" } },
            { "code": "LEGAL_REJECT", "from": "LEGAL_REVIEW", "to": "LEGAL_NO", "trigger": "manual", "order": 2, "name": { "en": "Reject", "ar": "رفض" } },
            { "code": "FIN_SAID_NO", "from": "DECIDE", "to": "REFUSED", "trigger": "automatic", "order": 1,
              "condition": { "field": "branches.FINANCE.outcome", "op": "eq", "value": "REJECTED" } },
            { "code": "LEGAL_SAID_NO", "from": "DECIDE", "to": "REFUSED", "trigger": "automatic", "order": 2,
              "condition": { "field": "branches.LEGAL.outcome", "op": "eq", "value": "REJECTED" } },
            { "code": "AGREED", "from": "DECIDE", "to": "VENDOR", "trigger": "automatic", "order": 3 },
            { "code": "CHECKED", "from": "VENDOR", "to": "DONE", "trigger": "joined", "order": 1 }
          ]
        }
        """;

    /// <summary>A vendor check: a buyer scores the vendor. Other definitions call it.</summary>
    public const string VendorCheck = """
        {
          "schemaVersion": 1,
          "key": "buying.vendor-check",
          "owner": "buying",
          "name": { "en": "Vendor check", "ar": "فحص المورد" },
          "variables": {
            "vendor": { "type": "string", "required": true },
            "score": { "type": "number" }
          },
          "steps": [
            { "code": "START", "kind": "start", "name": { "en": "Start", "ar": "البداية" } },
            { "code": "CHECK", "kind": "task", "name": { "en": "Check", "ar": "فحص" },
              "task": { "title": { "en": "Check {vars.vendor}", "ar": "فحص {vars.vendor}" }, "actors": { "groups": ["BUYERS"] } } },
            { "code": "CLEARED", "kind": "end", "name": { "en": "Cleared", "ar": "سليم" }, "outcome": "CLEARED" }
          ],
          "transitions": [
            { "code": "BEGIN", "from": "START", "to": "CHECK", "trigger": "automatic", "order": 1 },
            { "code": "SCORE", "from": "CHECK", "to": "CLEARED", "trigger": "manual", "order": 1, "name": { "en": "Score", "ar": "تقييم" },
              "form": [ { "key": "score", "label": { "en": "Score", "ar": "التقييم" }, "type": "number" } ] }
          ]
        }
        """;
}
