// Puts a picture taken in photo mode into the Photos app. iOS asks the player for permission the first time.
#import <UIKit/UIKit.h>

typedef void (*SixCityPhotoDone)(int ok);

@interface SixCityPhotoSaver : NSObject
@end

@implementation SixCityPhotoSaver
- (void)image:(UIImage *)image didFinishSavingWithError:(NSError *)error contextInfo:(void *)info {
    SixCityPhotoDone done = (SixCityPhotoDone)info;
    int ok = error == nil;
    dispatch_async(dispatch_get_main_queue(), ^{ done(ok); });
}
@end

extern "C" void SixCitySavePhoto(const void *bytes, int length, SixCityPhotoDone done) {
    static SixCityPhotoSaver *saver;
    if (!saver) saver = [SixCityPhotoSaver new];
    UIImage *image = [UIImage imageWithData:[NSData dataWithBytes:bytes length:length]];
    if (!image) { done(0); return; }
    UIImageWriteToSavedPhotosAlbum(image, saver, @selector(image:didFinishSavingWithError:contextInfo:), (void *)done);
}
