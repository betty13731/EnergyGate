FROM alpine:latest

RUN apk add --no-cache \
    dotnet10-sdk \
    fontconfig \
    font-dejavu \
    libice \
    libsm \
    libx11 \
    libxcursor \
    libxext \
    libxfixes \
    libxi \
    libxinerama \
    libxkbcommon \
    libxkbcommon-x11 \
    libxrandr \
    libxrender \
    mesa-gl \
    openbox \
    x11vnc \
    xdpyinfo \
    xvfb \
    && fc-cache -f

WORKDIR /workspace

COPY docker/avalonia/entrypoint.sh /usr/local/bin/avalonia-entrypoint
RUN sed -i 's/\r$//' /usr/local/bin/avalonia-entrypoint \
    && chmod +x /usr/local/bin/avalonia-entrypoint

EXPOSE 5900

ENTRYPOINT ["/usr/local/bin/avalonia-entrypoint"]