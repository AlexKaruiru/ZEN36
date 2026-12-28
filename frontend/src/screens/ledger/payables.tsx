"use client";

import { payables } from "@/components/ledger/trade";
import { AgingScreen } from "./trade/aging";
import { DocumentScreen } from "./trade/document";
import { CorrectDocumentScreen, NewDocumentScreen } from "./trade/document-new";
import { DocumentsScreen } from "./trade/documents";
import { PartiesScreen } from "./trade/parties";
import { PartyScreen } from "./trade/party";
import { SettlementScreen } from "./trade/settlement";
import { CorrectSettlementScreen, NewSettlementScreen } from "./trade/settlement-new";
import { SettlementsScreen } from "./trade/settlements";

export const Bills = () => <DocumentsScreen side={payables} />;
export const NewBill = () => <NewDocumentScreen side={payables} />;
export const Bill = () => <DocumentScreen side={payables} />;
export const Payments = () => <SettlementsScreen side={payables} />;
export const NewPayment = () => <NewSettlementScreen side={payables} />;
export const Payment = () => <SettlementScreen side={payables} />;
export const Suppliers = () => <PartiesScreen side={payables} />;
export const Supplier = () => <PartyScreen side={payables} />;
export const Aging = () => <AgingScreen side={payables} />;
export const CorrectBill = () => <CorrectDocumentScreen side={payables} />;
export const CorrectPayment = () => <CorrectSettlementScreen side={payables} />;
