"use client";

import { useQuery } from "@tanstack/react-query";
import { Alert, Card, CardBody, Facts, Section } from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type OrderChecks, type SalesOrder, sellingApi } from "@/lib/api/sales/selling";
import { formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { canDeliver } from "./shared";

export const allowCredit = "sales.credit.override";

/** Before it is approved, and as long as something has to be delivered. */
export const useOrderChecks = (order: SalesOrder) =>
  useQuery({
    queryKey: ["sales", "order", order.id, "checks"],
    queryFn: () => sellingApi.checks(order.id),
    enabled: order.status === "Pending" || canDeliver(order),
  }).data;

/** The customer's credit while the order waits for approval, and the stock it cannot get yet. */
export function OrderChecksCard({ order, checks }: { order: SalesOrder; checks: OrderChecks | undefined }) {
  const mayAllow = useCan(allowCredit);
  const credit = order.status === "Pending" ? checks?.credit : null;
  const missing = checks?.stock.filter((s) => s.missing > 0) ?? [];
  if (!credit && missing.length === 0) return null;
  const nameOf = (code: string) => order.lines.find((l) => l.itemCode === code)?.description ?? code;
  return (
    <Section title={msg("so.checks")}>
      <Card>
        <CardBody className="space-y-4">
          {credit?.reason && (
            <Alert tone="warning" title={msg("so.credit.stopped")}>
              {credit.overLimit && (
                <p>
                  {msg("so.credit.over", {
                    amount: formatMoney(credit.wouldOwe - (credit.limit ?? 0)),
                    currency: order.currencyCode,
                  })}
                </p>
              )}
              {credit.tooLate && (
                <p>{msg("so.credit.late", { days: credit.daysLate, allowed: credit.daysAllowed })}</p>
              )}
              <p>{msg(mayAllow ? "so.credit.mayAllow" : "so.credit.mayNot")}</p>
            </Alert>
          )}
          {credit && (
            <Facts
              items={[
                {
                  label: msg("so.credit.limit"),
                  value: credit.limit === null ? msg("so.credit.noLimit") : formatMoney(credit.limit),
                },
                { label: msg("so.credit.owes"), value: formatMoney(credit.owes) },
                { label: msg("so.credit.otherOrders"), value: formatMoney(credit.otherOrders) },
                { label: msg("so.credit.thisOrder"), value: formatMoney(credit.thisOrder) },
                {
                  label: msg("so.credit.wouldOwe"),
                  value: `${formatMoney(credit.wouldOwe)} ${order.currencyCode}`,
                },
                {
                  label: msg("so.credit.overdue"),
                  value: credit.overdue > 0 && formatMoney(credit.overdue),
                },
              ]}
            />
          )}
          {missing.length > 0 && (
            <Alert title={msg("so.stock.missing")}>
              <ul>
                {missing.map((s) => (
                  <li key={s.itemCode}>
                    {msg(s.reserved > 0 ? "so.stock.reserved" : "so.stock.line", {
                      item: nameOf(s.itemCode),
                      needed: formatNumber(s.needed),
                      onHand: formatNumber(s.onHand),
                      reserved: formatNumber(s.reserved),
                    })}
                  </li>
                ))}
              </ul>
            </Alert>
          )}
        </CardBody>
      </Card>
    </Section>
  );
}
