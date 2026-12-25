// Kilim: sistem paylaşım sayfası (16.12). Görsel + metin, UIActivityViewController ile; iPad'de ekranın ortasından açılır.
#import <UIKit/UIKit.h>
extern UIViewController* UnityGetGLViewController();

extern "C" void _KilimShare(const char* path, const char* text)
{
    NSString* p = path ? [NSString stringWithUTF8String:path] : nil;
    NSString* t = text ? [NSString stringWithUTF8String:text] : @"";
    NSMutableArray* items = [NSMutableArray array];
    if (t.length > 0) [items addObject:t];
    UIImage* img = p ? [UIImage imageWithContentsOfFile:p] : nil;
    if (img) [items addObject:img];
    if (items.count == 0) return;
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController* root = UnityGetGLViewController();
        UIActivityViewController* vc = [[UIActivityViewController alloc] initWithActivityItems:items applicationActivities:nil];
        if (vc.popoverPresentationController) {
            vc.popoverPresentationController.sourceView = root.view;
            vc.popoverPresentationController.sourceRect = CGRectMake(root.view.bounds.size.width / 2, root.view.bounds.size.height / 2, 1, 1);
            vc.popoverPresentationController.permittedArrowDirections = 0;
        }
        [root presentViewController:vc animated:YES completion:nil];
    });
}

// 0.6.3: TestFlight/geliştirici kurulumu mu? (makbuz adı "sandboxReceipt") — ölçüm sayaçları test kurulumunu saymaz
extern "C" bool _KilimIsTestInstall()
{
    NSURL* u = [[NSBundle mainBundle] appStoreReceiptURL];
    return u != nil && [[u lastPathComponent] isEqualToString:@"sandboxReceipt"];
}
