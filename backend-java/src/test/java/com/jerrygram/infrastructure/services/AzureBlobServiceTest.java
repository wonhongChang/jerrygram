package com.jerrygram.infrastructure.services;

import org.junit.jupiter.api.Test;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatIllegalArgumentException;

class AzureBlobServiceTest {
    @Test
    void resolvesAzuriteAccountPathWithoutIncludingItInTheContainer() {
        var service = new AzureBlobService("UseDevelopmentStorage=true");
        String url = "http://127.0.0.1:10000/devstoreaccount1/posts/photo.jpg";

        var blob = service.resolveBlob(url);

        assertThat(blob.getContainerName()).isEqualTo("posts");
        assertThat(blob.getBlobName()).isEqualTo("photo.jpg");
        assertThat(blob.getBlobUrl()).isEqualTo(url);
    }

    @Test
    void resolvesAzureHostAndNestedBlobWithoutQueryParameters() {
        String account = "https://photos.blob.core.windows.net";
        var service = new AzureBlobService("BlobEndpoint=" + account);
        String url = account + "/profiles/avatars/photo.jpg";

        var blob = service.resolveBlob(url + "?v=2");

        assertThat(blob.getContainerName()).isEqualTo("profiles");
        assertThat(blob.getBlobName()).isEqualTo("avatars/photo.jpg");
        assertThat(blob.getBlobUrl()).startsWith(account + "/profiles/").doesNotContain("?");
    }

    @Test
    void rejectsIncompleteUrlsAndUnrelatedAccounts() {
        var service = new AzureBlobService("UseDevelopmentStorage=true");

        assertThatIllegalArgumentException().isThrownBy(() -> service.resolveBlob("not a URL"));
        assertThatIllegalArgumentException().isThrownBy(() ->
                service.resolveBlob("http://127.0.0.1:10000/devstoreaccount1/posts/"));
        assertThatIllegalArgumentException().isThrownBy(() ->
                service.resolveBlob("http://127.0.0.1:10000/devstoreaccount10/posts/photo.jpg"));
    }
}
