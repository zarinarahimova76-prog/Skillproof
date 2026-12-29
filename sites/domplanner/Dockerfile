# Веб-версия планировщика дома: одна статическая страница
FROM nginx:1.27-alpine
ENV PORT=8080
COPY default.conf.template /etc/nginx/templates/default.conf.template
COPY index.html /usr/share/nginx/html/index.html
