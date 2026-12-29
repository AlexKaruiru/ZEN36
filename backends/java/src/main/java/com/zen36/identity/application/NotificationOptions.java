package com.zen36.identity.application;

/** zen36.notifications.*. appUrl: where people open the application, for the links in mails; empty = no links. */
public record NotificationOptions(Integer mailEveryMinutes, Integer keepDays, String appUrl) {

    public NotificationOptions {
        mailEveryMinutes = mailEveryMinutes == null ? 15 : mailEveryMinutes;
        keepDays = keepDays == null ? 180 : keepDays;
        appUrl = appUrl == null ? "" : appUrl.replaceAll("/+$", "");
    }
}
