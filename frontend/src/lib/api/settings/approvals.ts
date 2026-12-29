import { get, query } from "../client";
import type { components } from "../schema";

export type WaitingApproval = components["schemas"]["WaitingApprovalDto"];

/** `mine`: what the user entered and others decide on. Otherwise what the user may decide on. */
export const approvalsApi = {
  waiting: (mine = false) => get<WaitingApproval[]>(`/v1/iam/approvals${query({ mine })}`),
};
