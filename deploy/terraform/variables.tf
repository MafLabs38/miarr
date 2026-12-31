# Nothing about a particular installation lives here: set it in terraform.tfvars, which git ignores.

variable "docker_host" {
  description = "Docker daemon of the target host, for example ssh://user@host:22."
  type        = string
}

variable "ssh_opts" {
  description = "Extra options of the SSH connection, for example [\"-i\", \"/path/to/key\"]."
  type        = list(string)
  default     = []
}

variable "registry_username" {
  type    = string
  default = ""
}

variable "registry_token" {
  description = "Token with read:packages, only while the image is private."
  type        = string
  default     = ""
  sensitive   = true
}

variable "image_tag" {
  description = "Version of ghcr.io/maflabs38/miarr to run. A release, never \"latest\"."
  type        = string
}

variable "llama_image" {
  description = "llama.cpp server with CUDA, pinned by digest."
  type        = string
  default     = "ghcr.io/ggml-org/llama.cpp@sha256:e338e717d16dca5cfcfc65164fa480004429a414af71eff50e3acab935da4274"
}

variable "gpu" {
  description = "Give the model server the NVIDIA graphics card."
  type        = bool
  default     = true
}

variable "published_ip" {
  description = "Host address the interface listens on. Keep it away from the local network: a reverse proxy with authentication goes in front."
  type        = string
  default     = "127.0.0.1"
}

variable "published_port" {
  type    = number
  default = 8586
}

variable "password" {
  description = "Optional password of the built-in basic authentication (user \"miarr\"). Empty: none, the reverse proxy authenticates."
  type        = string
  default     = ""
  sensitive   = true
}

variable "identity_name" {
  description = "Name shown at the bottom of the menu (the lab or environment). Empty: Miarr."
  type        = string
  default     = ""
}

variable "identity_logo_path" {
  description = "Local png, shown at the bottom of the menu. Empty: the application's own drawing."
  type        = string
  default     = ""
}

variable "models" {
  description = "Model files to download: file name in llm/models.ini => path on huggingface.co."
  type        = map(string)
  default = {
    "ministral-3b.gguf" = "Abiray/Huihui-Ministral-3B-Instruct-2512-abliterated-GGUF/resolve/main/Huihui-Ministral-3B-Abliterated-Q4_K_M.gguf"
    "gemma-3-4b.gguf"   = "bartowski/mlabonne_gemma-3-4b-it-abliterated-GGUF/resolve/main/mlabonne_gemma-3-4b-it-abliterated-Q4_K_M.gguf"
    "qwen3.5-4b.gguf"   = "mradermacher/Huihui-Qwen3.5-4B-abliterated-GGUF/resolve/main/Huihui-Qwen3.5-4B-abliterated.Q4_K_M.gguf"
  }
}

variable "miarr_memory_mb" {
  type    = number
  default = 512
}

variable "llm_memory_mb" {
  description = "RAM limit of the model server (the model itself sits in video memory when a card is used)."
  type        = number
  default     = 6144
}
