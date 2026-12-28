"use client";

import { receivables } from "@/components/ledger/trade";
import { AgingScreen } from "./trade/aging";
import { DocumentScreen } from "./trade/document";
import { CorrectDocumentScreen, NewDocumentScreen } from "./trade/document-new";
import { DocumentsScreen } from "./trade/documents";
import { PartiesScreen } from "./trade/parties";
import { PartyScreen } from "./trade/party";
import { SettlementScreen } from "./trade/settlement";
import { CorrectSettlementScreen, NewSettlementScreen } from "./trade/settlement-new";
import { SettlementsScreen } from "./trade/settlements";

export const Invoices = () => <DocumentsScreen side={receivables} />;
export const NewInvoice = () => <NewDocumentScreen side={receivables} />;
export const Invoice = () => <DocumentScreen side={receivables} />;
export const Receipts = () => <SettlementsScreen side={receivables} />;
export const NewReceipt = () => <NewSettlementScreen side={receivables} />;
export const Receipt = () => <SettlementScreen side={receivables} />;
export const Customers = () => <PartiesScreen side={receivables} />;
export const Customer = () => <PartyScreen side={receivables} />;
export const Aging = () => <AgingScreen side={receivables} />;
export const CorrectInvoice = () => <CorrectDocumentScreen side={receivables} />;
export const CorrectReceipt = () => <CorrectSettlementScreen side={receivables} />;
