{{- define "factoryflow.labels" -}}
app.kubernetes.io/part-of: factoryflow
app.kubernetes.io/managed-by: {{ .Release.Service }}
helm.sh/chart: {{ .Chart.Name }}-{{ .Chart.Version }}
{{- end }}

{{- define "factoryflow.secretName" -}}
{{- default "app-secrets" .Values.secrets.existingSecret -}}
{{- end }}

{{- define "factoryflow.podSecurity" -}}
runAsNonRoot: true
seccompProfile: { type: RuntimeDefault }
{{- end }}

{{- define "factoryflow.containerSecurity" -}}
allowPrivilegeEscalation: false
capabilities: { drop: ["ALL"] }
{{- end }}
