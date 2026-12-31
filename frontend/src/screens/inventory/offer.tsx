"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ApprovalActions, changeFacts } from "@/components/approval-actions";
import { QueryState } from "@/components/query-state";
import { Button, Card, CardBody, Facts, PageHeader, toast } from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type Offer, stockApi } from "@/lib/api/inventory/stock";
import { formatDate, formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { OfferBadge, offerDays, offerHours, offerSays, useOfferScope } from "./offer-parts";
import { paths } from "./shared";

const refresh = [["inv"], ["pos", "catalog"]];

export default function OfferScreen() {
  const id = useScreenTab().params.id ?? "";
  const found = useQuery({ queryKey: ["inv", "offer", id], queryFn: () => stockApi.offer(id) });
  return <QueryState query={found}>{(o) => <OfferPage offer={o} />}</QueryState>;
}

function OfferPage({ offer }: { offer: Offer }) {
  const { setTitle } = useScreenTab();
  const { open } = useWorkspace();
  const mayEdit = useCan("inv.setup.edit") && offer.state !== "Stopped";
  const [stopping, setStopping] = useState(false);
  const scopeOf = useOfferScope();
  useEffect(() => setTitle(offer.name), [setTitle, offer.name]);
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {offer.name}
            <OfferBadge offer={offer} />
          </span>
        }
        description={offerSays(offer)}
        actions={
          <>
            {mayEdit && (
              <Button variant="secondary" onClick={() => open(`${paths.offers}/${offer.id}/correct`)}>
                {msg("correct.action")}
              </Button>
            )}
            {mayEdit && offer.status === "Approved" && offer.state !== "Ended" && (
              <Button variant="secondary" onClick={() => setStopping(true)}>
                {msg("offer.stop")}
              </Button>
            )}
            <ApprovalActions
              name={offer.name}
              record={{ status: offer.status, createdBy: offer.changedBy }}
              permission="inv.documents.approve"
              effect={msg("offer.approveEffect")}
              rejectEffect={msg("approval.rejectChange")}
              approve={(remarks) => stockApi.decideOffer(offer, "approve", remarks)}
              reject={(remarks) => stockApi.decideOffer(offer, "reject", remarks)}
              refresh={refresh}
            />
          </>
        }
      />
      <Card>
        <CardBody>
          <Facts
            items={[
              { label: msg("ledger.col.number"), value: offer.code },
              { label: msg("offer.what"), value: offerSays(offer) },
              { label: msg("offer.for"), value: scopeOf(offer), wide: true },
              { label: msg("offer.firstDay"), value: formatDate(offer.firstDay) },
              { label: msg("offer.lastDay"), value: formatDate(offer.lastDay) },
              { label: msg("offer.days"), value: offerDays(offer) },
              { label: msg("offer.hours"), value: offerHours(offer) },
              { label: msg("offer.stoppedBy"), value: offer.stoppedBy },
              { label: msg("offer.stoppedAt"), value: offer.stoppedAt && formatDateTime(offer.stoppedAt) },
              ...changeFacts(offer),
            ]}
          />
        </CardBody>
      </Card>
      {stopping && (
        <ActionDialog
          open
          danger
          onClose={() => setStopping(false)}
          title={msg("offer.stopOne", { name: offer.name })}
          description={msg("offer.stopBody")}
          submitLabel={msg("offer.stop")}
          action={() => stockApi.stopOffer(offer.id)}
          refresh={refresh}
          onDone={() => toast.success(msg("offer.stopped", { name: offer.name }))}
        />
      )}
    </>
  );
}
