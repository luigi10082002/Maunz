# Cópia de segurança e restauração (RNF08, RNF09): pg_dump 17, rclone (qualquer S3) e gpg.
FROM alpine:3.23
RUN apk add --no-cache postgresql17-client rclone gnupg tar
COPY *.sh /usr/local/bin/
RUN chmod +x /usr/local/bin/*.sh
# Sem cópia boa há 26 horas, o contêiner aparece como "unhealthy".
HEALTHCHECK --interval=15m --start-period=1h CMD test -n "$(find /copias/.ultima-copia -mmin -1560)"
CMD ["agendar.sh"]
