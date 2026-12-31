package com.zen36.inventory;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;

import com.zen36.inventory.contracts.OfferEngine;
import com.zen36.inventory.contracts.Offers.OfferKind;
import com.zen36.inventory.contracts.Offers.OfferLine;
import com.zen36.inventory.contracts.Offers.OfferRule;
import java.util.List;
import java.util.stream.StreamSupport;
import org.junit.jupiter.api.Test;
import org.springframework.core.io.ClassPathResource;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/** The cases of contracts/offer-cases.json, which .NET and the till run too: the three must agree to the cent. */
class OfferEngineTests {

    @Test
    void everySharedCaseComesOutAsAgreed() throws Exception {
        try (var file = new ClassPathResource("contracts/offer-cases.json").getInputStream()) {
            var cases = JsonMapper.shared().readTree(file);
            assertFalse(cases.isEmpty());
            for (var c : cases) {
                var offers = list(c.path("offers")).stream().map(o -> new OfferRule(o.path("code").asString(), "", OfferKind.valueOf(o.path("kind").asString()), o.path("value").decimalValue(),
                    count(o.path("quantity")), count(o.path("freeQuantity")), texts(o.path("items")), texts(o.path("groups")))).toList();
                var lines = list(c.path("lines")).stream().map(l -> new OfferLine(l.path("item").asString(), l.has("group") ? l.path("group").asString() : null,
                    l.path("quantity").decimalValue(), l.path("price").decimalValue(), l.path("pack").asBoolean(false))).toList();
                var got = OfferEngine.apply(offers, lines).stream().map(o -> o == null ? "none" : o.offer().code() + " " + o.discount()).toList();
                var wanted = list(c.path("expected")).stream()
                    .map(e -> e.isNull() ? "none" : e.path("offer").asString() + " " + e.path("discount").decimalValue().setScale(2)).toList();
                assertEquals(wanted, got, c.path("case").asString());
            }
        }
    }

    private static List<JsonNode> list(JsonNode array) { return StreamSupport.stream(array.spliterator(), false).toList(); }

    private static List<String> texts(JsonNode array) { return list(array).stream().map(JsonNode::asString).toList(); }

    private static Integer count(JsonNode number) { return number.isNumber() ? number.intValue() : null; }
}
