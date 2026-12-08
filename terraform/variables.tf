variable "project_id" {
  type        = string
  description = "GCP project ID da demo."
  default     = "fiap-x-vcosta"
}

variable "region" {
  type        = string
  description = "Região primária."
  default     = "us-central1"
}

variable "db_instance_name" {
  type        = string
  description = "Nome da instância Cloud SQL deste serviço."
  default     = "processamento-service-pg"
}

variable "db_tier" {
  type        = string
  description = "Tier da instância Cloud SQL."
  default     = "db-f1-micro"
}

variable "frames_bucket_name" {
  type        = string
  description = "Bucket frio de frames temporários e zip."
  default     = "fiap-x-processamento-frames"
}

variable "pubsub_max_delivery_attempts" {
  type        = number
  description = "Tentativas antes da DLQ (mínimo GCP = 5)."
  default     = 5
}
