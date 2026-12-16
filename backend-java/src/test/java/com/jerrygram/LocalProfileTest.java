package com.jerrygram;

import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.web.servlet.AutoConfigureMockMvc;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.mock.mockito.MockBean;
import org.springframework.core.env.Environment;
import org.springframework.test.web.servlet.MockMvc;

import javax.sql.DataSource;

import static org.assertj.core.api.Assertions.assertThat;
import static org.mockito.Mockito.never;
import static org.mockito.Mockito.verify;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

@SpringBootTest(args = {
        "--spring.config.location=classpath:/application-local.properties",
        "--spring.profiles.active=local",
        "--JERRYGRAM_ENV_FILE=./.env.example",
        "--spring.jpa.database-platform=org.hibernate.dialect.PostgreSQLDialect",
        "--spring.jpa.properties.hibernate.temp.use_jdbc_metadata_defaults=false"
})
@AutoConfigureMockMvc
class LocalProfileTest {
    @MockBean
    private DataSource dataSource;

    @Test
    void loadsExampleAndServesHealthWithoutDatabase(@Autowired Environment env, @Autowired MockMvc mvc) throws Exception {
        assertThat(env.getProperty("server.port")).isEqualTo("8081");
        assertThat(env.getProperty("spring.datasource.url")).isEqualTo("jdbc:postgresql://localhost:15433/jerrygram");
        assertThat(env.getProperty("spring.jpa.hibernate.ddl-auto")).isEqualTo("none");
        assertThat(env.getProperty("spring.data.redis.port")).isEqualTo("16380");
        assertThat(env.getProperty("spring.elasticsearch.uris")).isEqualTo("http://localhost:19200");
        assertThat(env.getProperty("recommendation.service.url")).isEqualTo("http://localhost:13001");
        mvc.perform(get("/api/health"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.service").value("jerrygram-java"));
        verify(dataSource, never()).getConnection();
    }
}
