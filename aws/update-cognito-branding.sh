#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 4 || $# -gt 5 ]]; then
    echo "Usage: $0 <user-pool-id> <client-id> <bg-image-path> <logo-path> [region]"
    exit 1
fi

USER_POOL_ID="$1"
CLIENT_ID="$2"
IMAGE="$3"
REGION="${4:-}"
LOGO="$4"
REGION="${5:-}"

if [[ ! -f "$IMAGE" ]]; then
    echo "Error: Image not found: $IMAGE"
    exit 1
fi

if [[ ! -f "$LOGO" ]]; then
    echo "Error: Logo not found: $LOGO"
    exit 1
fi

# Determine image extension
case "${IMAGE##*.}" in
    jpg|jpeg|JPG|JPEG) EXTENSION="JPEG" ;;
    png|PNG)           EXTENSION="PNG" ;;
    svg|SVG)           EXTENSION="SVG" ;;
    *)
        echo "Error: Unsupported image format: ${IMAGE##*.}"
        exit 1
        ;;
esac

AWS_ARGS=()
if [[ -n "$REGION" ]]; then
    AWS_ARGS=(--region "$REGION")
fi

# Find branding ID
BRANDING_ID=$(aws cognito-idp describe-managed-login-branding-by-client \
    --user-pool-id "$USER_POOL_ID" \
    --client-id "$CLIENT_ID" \
    --query 'ManagedLoginBranding.ManagedLoginBrandingId' \
    --output text \
    "${AWS_ARGS[@]+"${AWS_ARGS[@]}"}")

if [[ -z "$BRANDING_ID" || "$BRANDING_ID" == "None" ]]; then
    echo "Error: No managed login branding found for client $CLIENT_ID"
    exit 1
fi

echo "Updating branding $BRANDING_ID..."

# Create Base64 of images
mkdir -p /tmp/cognito-branding
base64 < "$IMAGE" | tr -d '\n' > /tmp/cognito-branding/cognito-background.base64
base64 < "$LOGO" | tr -d '\n' > /tmp/cognito-branding/cognito-logo.base64

# Generate request JSON
jq -n \
    --rawfile bytes /tmp/cognito-branding/cognito-background.base64 \
    --rawfile logo /tmp/cognito-branding/cognito-logo.base64 \
    --arg extension "$EXTENSION" \
    '{
        UseCognitoProvidedValues: false,
        Settings: {
            categories: {
                global: {
                    colorSchemeMode: "DYNAMIC"
                }
            },
            components: {
                form: {
                    logo: {
                        enabled: true,
                        formInclusion: "IN",
                        location: "CENTER",
                        position: "TOP"
                    }
                },
                primaryButton: {
                    darkMode: {
                        defaults: {
                            backgroundColor: "9333eaff"
                        },
                        hover: {
                            backgroundColor: "9333eaff"
                        },
                        active: {
                            backgroundColor: "9333eaff"
                        }
                    },
                    lightMode: {
                        defaults: {
                            backgroundColor: "9333eaff"
                        },
                        hover: {
                            backgroundColor: "9333eaff"
                        },
                        active: {
                            backgroundColor: "9333eaff"
                        }
                    }
                }
            },
           componentClasses: {
               link: {
                   darkMode: {
                       defaults: { textColor: "9333eaff" },
                       hover: { textColor: "9333eaff" }
                   },
                   lightMode: {
                       defaults: { textColor: "9333eaff" },
                       hover: { textColor: "9333eaff" }
                   }
               }
           }
        },
        Assets: [
            {
                Category: "PAGE_BACKGROUND",
                ColorMode: "DARK",
                Extension: $extension,
                Bytes: $bytes
            },
            {
                Category: "PAGE_BACKGROUND",
                ColorMode: "LIGHT",
                Extension: $extension,
                Bytes: $bytes
            },
            {
                Category: "FORM_LOGO",
                ColorMode: "DARK",
                Extension: "PNG",
                Bytes: $logo
            },
            {
                Category: "FORM_LOGO",
                ColorMode: "LIGHT",
                Extension: "PNG",
                Bytes: $logo
            }
        ]
    }' > /tmp/cognito-branding/cognito-branding.json

REQUEST_SIZE=$(wc -c < /tmp/cognito-branding/cognito-branding.json | tr -d ' ')
echo "Request size: $((REQUEST_SIZE / 1024)) KB (Limit is 2000 KB)"

# Update branding
aws cognito-idp update-managed-login-branding \
    --user-pool-id "$USER_POOL_ID" \
    --managed-login-branding-id "$BRANDING_ID" \
    --cli-input-json file:///tmp/cognito-branding/cognito-branding.json \
    --no-cli-pager \
    "${AWS_ARGS[@]+"${AWS_ARGS[@]}"}"

echo "Managed login background updated successfully."

rm -R /tmp/cognito-branding
echo "Cleaned up temporary files."
