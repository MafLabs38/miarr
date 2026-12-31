locals {
  labels = {
    "managed-by" = "terraform"
    "project"    = "miarr"
  }

  log_opts = { "max-size" = "20m", "max-file" = "2" }

  # One line per model: download it when it is not there yet.
  download_script = join("\n", concat(
    ["set -e"],
    [for file, path in var.models : "[ -f /models/${file} ] || { curl -fsSL --retry 3 -o /models/${file}.part https://huggingface.co/${path} && mv /models/${file}.part /models/${file}; }"],
  ))
}

resource "docker_network" "miarr" {
  name = "miarr"
}

# The volume holds the Telegram sessions (full access to the accounts) and the database: back it up, never delete it.
resource "docker_volume" "config" {
  name = "miarr-config"

  lifecycle {
    prevent_destroy = true
  }
}

resource "docker_volume" "models" {
  name = "miarr-llm-models"
}

resource "docker_image" "miarr" {
  name         = "ghcr.io/maflabs38/miarr:${var.image_tag}"
  keep_locally = true
}

resource "docker_image" "llama" {
  name         = var.llama_image
  keep_locally = true
}

# Runs once, then stops.
resource "docker_container" "models" {
  name       = "miarr-llm-models"
  image      = docker_image.llama.image_id
  entrypoint = ["sh", "-c"]
  command    = [local.download_script]
  must_run   = false
  attach     = true
  logs       = true
  restart    = "no"
  log_driver = "json-file"
  log_opts   = local.log_opts

  volumes {
    volume_name    = docker_volume.models.name
    container_path = "/models"
  }

  dynamic "labels" {
    for_each = local.labels
    content {
      label = labels.key
      value = labels.value
    }
  }
}

# llama.cpp in router mode. No model is loaded at start: the "Modèle" page starts one. Not published.
resource "docker_container" "llm" {
  name       = "miarr-llm"
  image      = docker_image.llama.image_id
  command    = ["--models-preset", "/presets/models.ini", "--models-max", "1", "--no-models-autoload", "--host", "0.0.0.0", "--port", "8080"]
  gpus       = var.gpu ? "all" : null
  memory     = var.llm_memory_mb
  restart    = "unless-stopped"
  log_driver = "json-file"
  log_opts   = local.log_opts

  upload {
    file    = "/presets/models.ini"
    content = file("${path.module}/../../llm/models.ini")
  }

  volumes {
    volume_name    = docker_volume.models.name
    container_path = "/models"
    read_only      = true
  }

  networks_advanced {
    name    = docker_network.miarr.name
    aliases = ["llm"]
  }

  dynamic "labels" {
    for_each = local.labels
    content {
      label = labels.key
      value = labels.value
    }
  }

  depends_on = [docker_container.models]

  lifecycle {
    ignore_changes = [memory_swap]
  }
}

resource "docker_container" "miarr" {
  name       = "miarr"
  image      = docker_image.miarr.image_id
  memory     = var.miarr_memory_mb
  restart    = "unless-stopped"
  log_driver = "json-file"
  log_opts   = local.log_opts

  security_opts = ["no-new-privileges:true"]
  capabilities {
    drop = ["ALL"]
  }

  env = compact([
    "MIARR__LLM__BASEURL=http://llm:8080/v1",
    "MIARR__LLM__MANAGEMENTURL=http://llm:8080",
    var.identity_name == "" ? "" : "MIARR__IDENTITY__NAME=${var.identity_name}",
    var.identity_logo_path == "" ? "" : "MIARR__IDENTITY__LOGOFILE=/branding/logo.png",
    var.password == "" ? "" : "MIARR__AUTH__PASSWORDFILE=/run/miarr/password",
  ])

  dynamic "upload" {
    for_each = var.identity_logo_path == "" ? [] : [var.identity_logo_path]
    content {
      file           = "/branding/logo.png"
      content_base64 = filebase64(upload.value)
    }
  }

  dynamic "upload" {
    for_each = var.password == "" ? [] : [1]
    content {
      file    = "/run/miarr/password"
      content = var.password
    }
  }

  volumes {
    volume_name    = docker_volume.config.name
    container_path = "/config"
  }

  ports {
    internal = 8586
    external = var.published_port
    ip       = var.published_ip
  }

  networks_advanced {
    name = docker_network.miarr.name
  }

  dynamic "labels" {
    for_each = local.labels
    content {
      label = labels.key
      value = labels.value
    }
  }

  depends_on = [docker_container.llm]

  lifecycle {
    ignore_changes = [memory_swap]
  }
}
