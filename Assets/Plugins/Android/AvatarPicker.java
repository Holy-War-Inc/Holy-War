package com.holywar.profile;

import android.app.Activity;
import android.app.Fragment;
import android.app.FragmentManager;
import android.content.ActivityNotFoundException;
import android.content.ContentResolver;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.ImageDecoder;
import android.graphics.Matrix;
import android.media.ExifInterface;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.MediaStore;

import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.util.concurrent.atomic.AtomicReference;

@SuppressWarnings("deprecation")
public final class AvatarPicker extends Fragment {
    private static final String TAG = "holywar.avatar.picker";
    private static final String DESTINATION = "destination";
    private static final int PICK_PHOTO = 1;
    private static final int SIZE = 256;
    private static final AtomicReference<String> RESULT = new AtomicReference<>();

    public static void choose(Activity activity, String destination) {
        RESULT.set(null);
        activity.runOnUiThread(() -> {
            FragmentManager fragments = activity.getFragmentManager();
            if (fragments.findFragmentByTag(TAG) != null || fragments.isStateSaved()) {
                RESULT.set("error");
                return;
            }

            AvatarPicker picker = new AvatarPicker();
            Bundle arguments = new Bundle();
            arguments.putString(DESTINATION, destination);
            picker.setArguments(arguments);
            fragments.beginTransaction().add(picker, TAG).commitNow();
            picker.open();
        });
    }

    public static String takeResult() {
        return RESULT.getAndSet(null);
    }

    private void open() {
        if (Build.VERSION.SDK_INT >= 33) {
            try {
                startActivityForResult(new Intent(MediaStore.ACTION_PICK_IMAGES).setType("image/*"), PICK_PHOTO);
                return;
            } catch (ActivityNotFoundException ignored) {
                // Use the document picker on devices without a photo picker.
            }
        }

        Intent documents = new Intent(Intent.ACTION_OPEN_DOCUMENT);
        documents.addCategory(Intent.CATEGORY_OPENABLE);
        documents.setType("image/*");
        try {
            startActivityForResult(documents, PICK_PHOTO);
        } catch (ActivityNotFoundException ignored) {
            finish("error");
        }
    }

    @Override
    public void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        if (request != PICK_PHOTO) return;
        if (result != Activity.RESULT_OK) {
            finish("cancelled");
            return;
        }

        Uri photo = data == null ? null : data.getData();
        if (photo == null) {
            finish("error");
            return;
        }

        ContentResolver resolver = getActivity().getContentResolver();
        String destination = getArguments().getString(DESTINATION);
        new Thread(() -> {
            try {
                saveThumbnail(resolver, photo, destination);
                RESULT.set("saved");
            } catch (IOException | RuntimeException error) {
                RESULT.set("error");
            }
        }, "HolyWarAvatar").start();
        removePicker();
    }

    private void finish(String result) {
        RESULT.set(result);
        removePicker();
    }

    private void removePicker() {
        getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
    }

    private static void saveThumbnail(ContentResolver resolver, Uri photo, String path) throws IOException {
        Bitmap original = Build.VERSION.SDK_INT >= 28 ? decodePhoto(resolver, photo) : decodeLegacy(resolver, photo);
        if (original == null) throw new IOException("Could not decode image");
        int edge = Math.min(original.getWidth(), original.getHeight());
        Bitmap crop = Bitmap.createBitmap(original, (original.getWidth() - edge) / 2,
                (original.getHeight() - edge) / 2, edge, edge);
        Bitmap thumbnail = Bitmap.createScaledBitmap(crop, SIZE, SIZE, true);
        try (FileOutputStream output = new FileOutputStream(path)) {
            if (!thumbnail.compress(Bitmap.CompressFormat.JPEG, 89, output))
                throw new IOException("Could not save image");
        } finally {
            if (thumbnail != crop) thumbnail.recycle();
            if (crop != original) crop.recycle();
            original.recycle();
        }
    }

    private static Bitmap decodePhoto(ContentResolver resolver, Uri photo) throws IOException {
        return ImageDecoder.decodeBitmap(ImageDecoder.createSource(resolver, photo), (decoder, info, source) -> {
            decoder.setAllocator(ImageDecoder.ALLOCATOR_SOFTWARE);
            int dimension = Math.max(info.getSize().getWidth(), info.getSize().getHeight());
            decoder.setTargetSampleSize(sampleSize(dimension));
        });
    }

    private static Bitmap decodeLegacy(ContentResolver resolver, Uri photo) throws IOException {
        BitmapFactory.Options options = new BitmapFactory.Options();
        options.inJustDecodeBounds = true;
        try (InputStream input = resolver.openInputStream(photo)) {
            BitmapFactory.decodeStream(input, null, options);
        }
        options.inSampleSize = sampleSize(Math.max(options.outWidth, options.outHeight));
        options.inJustDecodeBounds = false;
        Bitmap bitmap;
        try (InputStream input = resolver.openInputStream(photo)) {
            bitmap = BitmapFactory.decodeStream(input, null, options);
        }
        if (bitmap == null) return null;

        try (InputStream input = resolver.openInputStream(photo)) {
            ExifInterface exif = new ExifInterface(input);
            Matrix orientation = new Matrix();
            switch (exif.getAttributeInt(ExifInterface.TAG_ORIENTATION, ExifInterface.ORIENTATION_NORMAL)) {
                case ExifInterface.ORIENTATION_FLIP_HORIZONTAL: orientation.setScale(-1, 1); break;
                case ExifInterface.ORIENTATION_ROTATE_180: orientation.setRotate(180); break;
                case ExifInterface.ORIENTATION_FLIP_VERTICAL: orientation.setScale(1, -1); break;
                case ExifInterface.ORIENTATION_TRANSPOSE: orientation.setScale(-1, 1); orientation.postRotate(270); break;
                case ExifInterface.ORIENTATION_ROTATE_90: orientation.setRotate(90); break;
                case ExifInterface.ORIENTATION_TRANSVERSE: orientation.setScale(-1, 1); orientation.postRotate(90); break;
                case ExifInterface.ORIENTATION_ROTATE_270: orientation.setRotate(270); break;
                default: break;
            }
            if (orientation.isIdentity()) return bitmap;
            Bitmap rotated = Bitmap.createBitmap(bitmap, 0, 0, bitmap.getWidth(), bitmap.getHeight(), orientation, true);
            bitmap.recycle();
            return rotated;
        } catch (IOException ignored) {
            return bitmap;
        }
    }

    private static int sampleSize(int dimension) {
        int sample = 1;
        while (dimension / sample > 1600) sample *= 2;
        return sample;
    }
}
