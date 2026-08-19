# کلید امضای بازی

این پوشه شامل کلید امضای نسخهٔ نهایی بازی است. این کلید را نگه دار — برای اینکه کاربران بتوانند
نسخهٔ جدید را بدون حذف نسخهٔ قبلی نصب کنند، **باید همهٔ نسخه‌ها با همین کلید امضا شوند**.

## فایل‌ها
| فایل | توضیح |
|---|---|
| `seiveroz-release.p12` | Keystore به فرمت PKCS#12 (قابل استفاده در Android Studio و apksigner) |
| `seiveroz-key.pem` | کلید خصوصی (PKCS#8) |
| `seiveroz-cert.pem` | گواهی (X.509) |

## مشخصات کلید
- **نام مستعار (alias):** `seiveroz`
- **رمز عبور:** `seiveroz123`
- **موضوع (CN):** `Seiveroz Dungeon Flicker`
- **اعتبار:** تا سال ۲۰۵۶

## امضا با apksigner (اندروید SDK)
```bash
apksigner sign \
  --ks signing/seiveroz-release.p12 \
  --ks-key-alias seiveroz \
  --ks-pass pass:seiveroz123 \
  --key-pass pass:seiveroz123 \
  --out app-signed.apk \
  app-unsigned.apk
```

## امضا با همین اسکریپت (بدون جاوا — Node.js)
با کتابخانهٔ `apk_sign_ts`:
```js
import { ApkSigner, SigningKey } from 'apk_sign_ts';
const signer = new ApkSigner({
  signingKey: SigningKey.fromPEM(
    readFileSync('signing/seiveroz-key.pem', 'utf8'),
    readFileSync('signing/seiveroz-cert.pem', 'utf8')
  )
});
const { signedApk } = await signer.sign(apkBytes);
```

⚠️ **هشدار:** این کلید خصوصی است. آن را در مخازن عمومی منتشر نکن.
