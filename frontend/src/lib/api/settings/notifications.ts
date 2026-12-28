import { get, query, send } from "../client";
import type { components } from "../schema";

type Schemas = components["schemas"];

export type Notification = Schemas["NotificationDto"];
export type NotificationCategory = Schemas["NotificationCategory"];
export type NotificationDelivery = Schemas["NotificationDelivery"];
export type NotificationPreferences = Schemas["NotificationPreferencesDto"];

const mine = "/v1/iam/notifications";

/** The signed-in user's own. */
export const notificationsApi = {
  list: (filter: { unread?: boolean; take?: number } = {}) => get<Notification[]>(mine + query(filter)),
  count: () => get<Schemas["NotificationCountDto"]>(`${mine}/count`),
  /** Without ids: all of them. */
  read: (ids?: string[]) =>
    send<Schemas["NotificationCountDto"]>("POST", `${mine}/read`, { ids: ids ?? null }),
  preferences: () => get<NotificationPreferences>(`${mine}/preferences`),
  setPreferences: (wish: Omit<NotificationPreferences, "mailTo">) =>
    send<NotificationPreferences>("PUT", `${mine}/preferences`, wish),
};
