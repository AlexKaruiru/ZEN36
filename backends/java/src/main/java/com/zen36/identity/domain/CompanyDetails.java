package com.zen36.identity.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Table;
import java.util.Base64;
import java.util.Locale;
import java.util.UUID;

/** What the client's papers print besides the company's name. One row, with the id of the company's OrgUnit. */
@Entity
@Table(name = "company_details", schema = "iam")
public class CompanyDetails extends AuditableEntity {

    /** A data URL. The screen shrinks the picture first, so this is far more than a sharp logo needs. */
    private static final int MAX_LOGO = 200_000;
    private static final String PNG = "data:image/png;base64,";
    private static final String JPEG = "data:image/jpeg;base64,";

    @Column(name = "address", length = 300)
    private String address;

    @Column(name = "phone", length = 50)
    private String phone;

    @Column(name = "email", length = 100)
    private String email;

    @Column(name = "website", length = 100)
    private String website;

    @Column(name = "tax_pin", length = 20)
    private String taxPin;

    /** Bank account or paybill, printed on invoices and statements. */
    @Column(name = "payment_details", length = 500)
    private String paymentDetails;

    @Column(name = "logo", length = 200000)
    private String logo;

    /** Of the screens, for everyone who has not picked their own: a ready-made colour (green) or #rrggbb. */
    @Column(name = "colour", length = 20)
    private String colour;

    protected CompanyDetails() { }

    public CompanyDetails(UUID companyId) { id = companyId; }

    /** Replaces everything; empty = not printed. */
    public void change(String newAddress, String newPhone, String newEmail, String newWebsite, String newPin, String newLogo, String howToPay, String newColour) {
        var a = clean(newAddress);
        var p = clean(newPhone);
        var e = clean(newEmail);
        var w = clean(newWebsite);
        var pay = clean(howToPay);
        var pin = clean(newPin) == null ? null : clean(newPin).toUpperCase();
        var picture = clean(newLogo);
        if (longer(a, 300) || longer(p, 50) || longer(e, 100) || longer(w, 100) || longer(pay, 500)) {
            throw IdentityErrors.companyInvalid("Address up to 300 characters, phone 50, e-mail and website 100, how to pay 500.").toException();
        }
        if (e != null && (e.contains(" ") || e.indexOf('@') <= 0 || e.endsWith("@"))) {
            throw IdentityErrors.companyInvalid("The e-mail address is not complete.").toException();
        }
        if (pin != null && !pin.matches("[A-Z0-9]{5,20}")) {
            throw IdentityErrors.companyInvalid("The tax PIN has 5 to 20 letters and digits, such as P051234567A.").toException();
        }
        if (picture != null && !isPicture(picture)) {
            throw IdentityErrors.companyInvalid("The logo must be a PNG or JPEG picture of at most 150 KB.").toException();
        }
        // The names are the frontend's (skins.ts): one it does not know shows the usual colour.
        var c = clean(newColour) == null ? null : clean(newColour).toLowerCase(Locale.ROOT);
        if (c != null && !c.matches("#[0-9a-f]{6}|[a-z]{1,20}")) {
            throw IdentityErrors.companyInvalid("The colour is the name of a ready-made one, or # and six digits or letters a to f.").toException();
        }
        colour = c;
        address = a;
        phone = p;
        email = e;
        website = w;
        taxPin = pin;
        paymentDetails = pay;
        logo = picture;
    }

    private static String clean(String value) { return value == null || value.isBlank() ? null : value.trim(); }

    private static boolean longer(String value, int max) { return value != null && value.length() > max; }

    /** The first bytes must be those of a PNG or JPEG: a file named so may be something else. */
    private static boolean isPicture(String url) {
        var png = url.startsWith(PNG);
        if (url.length() > MAX_LOGO || (!png && !url.startsWith(JPEG))) {
            return false;
        }
        try {
            var b = Base64.getDecoder().decode(url.substring((png ? PNG : JPEG).length()));
            return png ? b.length > 4 && b[0] == (byte) 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47
                : b.length > 3 && b[0] == (byte) 0xFF && b[1] == (byte) 0xD8 && b[2] == (byte) 0xFF;
        } catch (IllegalArgumentException notBase64) {
            return false;
        }
    }

    public String getAddress() { return address; }
    public String getPhone() { return phone; }
    public String getEmail() { return email; }
    public String getWebsite() { return website; }
    public String getTaxPin() { return taxPin; }
    public String getPaymentDetails() { return paymentDetails; }
    public String getLogo() { return logo; }
    public String getColour() { return colour; }
}
