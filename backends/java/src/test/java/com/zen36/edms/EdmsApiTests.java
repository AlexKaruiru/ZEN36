package com.zen36.edms;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.security.SecurityWeb;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import org.springframework.mock.web.MockHttpServletResponse;
import org.springframework.mock.web.MockMultipartFile;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.request.MockMvcRequestBuilders;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/** The .NET story of a document on the Java backend, and what .NET's own test leaves out: folders, search, tags, one file for the same bytes, links taken off. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,edms", "zen36.edms.max-file-megabytes=1"})
class EdmsApiTests extends ApiTest {

    private static final String DOCUMENTS = "edms/documents";
    private static final int TOO_LARGE = 1024 * 1024 + 1;

    @TempDir
    static Path folder;

    @DynamicPropertySource
    static void store(DynamicPropertyRegistry registry) { registry.add("zen36.edms.storage-path", folder::toString); }

    /** fields: name, value, name, value. */
    private MockHttpServletResponse send(String path, String name, byte[] content, String... fields) throws Exception {
        var mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        if (content == null) {
            return mvc.perform(MockMvcRequestBuilders.get("/api/v1/" + path).header("X-Dev-User", "maker")).andReturn().getResponse();
        }
        var request = MockMvcRequestBuilders.multipart("/api/v1/" + path).file(new MockMultipartFile("file", name, "text/plain", content));
        for (var i = 0; i < fields.length; i += 2) {
            request.param(fields[i], fields[i + 1]);
        }
        return mvc.perform(request.header("X-Dev-User", "maker")).andReturn().getResponse();
    }

    private JsonNode uploaded(int status, String path, String name, String text, String... fields) throws Exception {
        var answer = send(path, name, text.getBytes(StandardCharsets.UTF_8), fields);
        var body = answer.getContentAsString(StandardCharsets.UTF_8);
        assertEquals(status, answer.getStatus(), body);
        return JsonMapper.shared().readTree(body);
    }

    private String content(String path) throws Exception { return send(path, null, null).getContentAsString(); }

    private Reply post(String path, String json) throws Exception { return expect(200, "maker", "POST", path, json); }

    private int found(String query) throws Exception { return get(DOCUMENTS + "?" + query).body().size(); }

    private static long kept() throws Exception {
        try (var files = Files.walk(folder)) {
            return files.filter(Files::isRegularFile).count();
        }
    }

    @Test
    void documentsKeepVersionsAndRespectLegalHold() throws Exception {
        var parent = created("edms/folders", "{'name':'Contracts'}").text("id");
        var leases = created("edms/folders", "{'name':'Leases','parentId':'" + parent + "'}");
        assertEquals("/Contracts/Leases", leases.text("path"));
        refused(409, "edms.folder_exists", "maker", "POST", "edms/folders", "{'name':'contracts'}");
        refused(400, "edms.name_invalid", "maker", "POST", "edms/folders", "{'name':'A/B'}");

        var document = uploaded(201, DOCUMENTS, "lease.txt", "Lease version one", "title", "Office lease", "folderId", leases.text("id"), "category", "Lease", "tags", "Signed, sealed", "module", "legal",
            "recordType", "legal.contract", "recordId", "c-1");
        assertEquals("DOC-000001 1 signed, sealed c-1", document.path("number").asString() + " " + document.path("currentVersion").asInt() + " " + document.path("tags").path(0).asString() + " "
            + document.path("links").path(0).path("recordId").asString());
        var one = DOCUMENTS + "/" + document.path("id").asString();
        refusals(one);
        versions(one);
        links(one);
        search(leases.text("id"));
        holdAndRetention(one);
        archive();
        assertTrue(sqlRefused("UPDATE edms.documents SET retain_until = '2027-01-01' WHERE retain_until IS NOT NULL"));
        assertTrue(sqlRefused("UPDATE edms.document_versions SET sha256 = 'x'"));
        assertTrue(sqlRefused("DELETE FROM edms.documents"));
        assertEquals("[\"signed, sealed\"]", scalar("SELECT new_values->>'Tags' FROM edms.audit_log WHERE entity_type = 'Document' ORDER BY changed_at LIMIT 1"));
    }

    private void refusals(String one) throws Exception {
        assertEquals("edms.file_type_not_allowed", uploaded(400, DOCUMENTS, "run.exe", "MZ", "title", "Program").path("code").asString());
        assertEquals("edms.file_empty", uploaded(400, DOCUMENTS, "empty.txt", "", "title", "Empty").path("code").asString());
        assertEquals("edms.name_invalid", uploaded(400, DOCUMENTS, "a.txt", "No title").path("code").asString());
        assertEquals("edms.file_too_large", uploaded(400, one + "/versions", "large.txt", "x".repeat(TOO_LARGE)).path("code").asString());
        assertEquals("edms.link_invalid", uploaded(400, DOCUMENTS, "a.txt", "Bad link", "title", "Bad link", "module", "LEGAL!", "recordType", "x", "recordId", "y").path("code").asString());
    }

    private void versions(String one) throws Exception {
        var after = uploaded(200, one + "/versions", "lease-signed.txt", "Lease version two, signed", "comment", "Signed copy");
        assertEquals("2 2 lease-signed.txt", after.path("currentVersion").asInt() + " " + after.path("versions").size() + " " + after.path("versions").path(0).path("fileName").asString());
        assertEquals("Lease version two, signed", content(one + "/content"));
        assertEquals("Lease version one", content(one + "/content?version=1"));
        refused(404, "edms.version_not_found", "maker", "GET", one + "/content?version=3", null);
        var before = kept();
        uploaded(200, one + "/versions", "again.txt", "Lease version one"); // the same bytes are kept once
        assertEquals(before, kept());
    }

    private void links(String one) throws Exception {
        var body = "{'module':'legal','recordType':'contract','recordId':'CON-000001'}";
        post(one + "/links", body);
        var linked = post(one + "/links", body); // twice: nothing happens
        assertEquals(2, linked.body().path("links").size());
        assertEquals(1, found("module=legal&recordType=contract&recordId=CON-000001"));
        var left = expect(200, "maker", "DELETE", one + "/links/" + linked.body().path("links").path(1).path("id").asString(), null);
        assertEquals("c-1", left.body().path("links").path(0).path("recordId").asString());
        assertEquals(0, found("module=legal&recordType=contract"));
    }

    private void search(String folderId) throws Exception {
        assertEquals("1 1 1 0 0", found("folderId=" + folderId) + " " + found("tag=SIGNED, sealed") + " " + found("text=doc-0000") + " " + found("text=%25") + " " + found("tag=signed"));
    }

    private void holdAndRetention(String one) throws Exception {
        assertTrue(post(one + "/legal-hold", "{'hold':true}").body().path("legalHold").asBoolean());
        refused(422, "edms.legal_hold", "maker", "POST", one + "/archive", null);
        post(one + "/retention", "{'retainUntil':'2033-12-31'}");
        refused(422, "edms.retention_shortened", "maker", "POST", one + "/retention", "{'retainUntil':'2030-01-01'}");
        post(one + "/legal-hold", "{'hold':false}");
        refused(422, "edms.retained", "maker", "POST", one + "/archive", null);
        var moved = expect(200, "maker", "PUT", one, "{'title':'Head office lease','tags':['Signed']}");
        assertEquals("Head office lease null signed", moved.text("title") + " " + moved.text("folderId") + " " + moved.body().path("tags").path(0).asString());
    }

    private void archive() throws Exception {
        var memo = DOCUMENTS + "/" + uploaded(201, DOCUMENTS, "memo.txt", "Old memo", "title", "Old memo").path("id").asString();
        post(memo + "/archive", null);
        assertEquals("0 1", found("text=memo") + " " + found("text=memo&includeArchived=true"));
        refused(422, "edms.archived", "maker", "PUT", memo, "{'title':'New memo'}");
        assertTrue(sqlRefused("UPDATE edms.documents SET archived_at = NULL WHERE title = 'Old memo'"));
    }
}
