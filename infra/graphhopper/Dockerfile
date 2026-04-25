FROM eclipse-temurin:21-jre-jammy

ARG GRAPHHOPPER_VERSION=11.0

WORKDIR /opt/graphhopper

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

RUN curl -fsSL "https://repo1.maven.org/maven2/com/graphhopper/graphhopper-web/${GRAPHHOPPER_VERSION}/graphhopper-web-${GRAPHHOPPER_VERSION}.jar" \
    -o /opt/graphhopper/graphhopper-web.jar

COPY config.yml /opt/graphhopper/config.yml

EXPOSE 8989 8990

ENTRYPOINT ["java", "-Xms1g", "-Xmx6g", "-jar", "/opt/graphhopper/graphhopper-web.jar", "server", "/opt/graphhopper/config.yml"]
