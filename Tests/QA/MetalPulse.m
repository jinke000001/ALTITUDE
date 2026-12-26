// A standalone probe for validating external Metal timing tools.
// No Unity dependency. Produces a moving gradient and two intentional gaps.
#import <Cocoa/Cocoa.h>
#import <QuartzCore/CAMetalLayer.h>
#import <Metal/Metal.h>

static void printDisplay(void) {
    NSMutableArray *screens = [NSMutableArray array];
    for (NSScreen *s in [NSScreen screens]) {
        CGDirectDisplayID d = [s.deviceDescription[@"NSScreenNumber"] unsignedIntValue];
        CGDisplayModeRef m = CGDisplayCopyDisplayMode(d);
        if (!m) continue;
        [screens addObject:@{
            @"builtin": @(CGDisplayIsBuiltin(d)!=0), @"main": @(CGDisplayIsMain(d)!=0),
            @"mode_px": @[@(CGDisplayModeGetPixelWidth(m)),@(CGDisplayModeGetPixelHeight(m))],
            @"points": @[@(CGDisplayModeGetWidth(m)), @(CGDisplayModeGetHeight(m))],
            @"scale": @(s.backingScaleFactor), @"max_fps": @(s.maximumFramesPerSecond),
            @"refresh_min_s": @(s.minimumRefreshInterval), @"refresh_max_s": @(s.maximumRefreshInterval),
            @"fixed_mode_hz_or_zero": @(CGDisplayModeGetRefreshRate(m))
        }];
        CGDisplayModeRelease(m);
    }
    NSDictionary *info = @{@"displays":screens, @"low_power_mode":@(NSProcessInfo.processInfo.lowPowerModeEnabled),
                           @"thermal_state":@(NSProcessInfo.processInfo.thermalState)};
    NSData *json = [NSJSONSerialization dataWithJSONObject:info options:0 error:nil];
    fwrite(json.bytes, 1, json.length, stdout);
    fputc('\n', stdout);
}

// "open -n" semantics with the newly launched app's PID, without enumerating
// processes or looking up a bundle name. The Python caller waits on this PID.
static void launchNewInstance(void) {
    NSArray<NSString *> *args = NSProcessInfo.processInfo.arguments;
    NSURL *url = [NSURL fileURLWithPath:args[2] isDirectory:YES];
    NSWorkspaceOpenConfiguration *cfg = NSWorkspaceOpenConfiguration.configuration;
    cfg.createsNewApplicationInstance = YES;
    cfg.allowsRunningApplicationSubstitution = NO;
    cfg.activates = YES;
    cfg.addsToRecentItems = NO;
    cfg.arguments = [args subarrayWithRange:NSMakeRange(3,args.count-3)];
    cfg.environment = @{@"METAL_PERFORMANCE_PER_FRAME_SIGNPOSTS":@"1"};
    double request = NSDate.date.timeIntervalSince1970 * 1000;
    [NSWorkspace.sharedWorkspace openApplicationAtURL:url configuration:cfg
        completionHandler:^(NSRunningApplication *app, NSError *error) {
            if (!app || app.processIdentifier<=0 || app.terminated ||
                ![app.bundleURL.URLByResolvingSymlinksInPath.path
                    isEqualToString:url.URLByResolvingSymlinksInPath.path]) {
                fprintf(stderr,"Launch Services did not return the requested app, code %ld\n",
                        (long)error.code);
                exit(2);
            }
            printf("{\"pid\":%d,\"request_ms\":%.3f,\"callback_ms\":%.3f}\n",
                   app.processIdentifier,request,NSDate.date.timeIntervalSince1970*1000);
            fflush(stdout);
            exit(0);
        }];
    dispatch_main();
}

int main(int argc, const char *argv[]) {
    @autoreleasepool {
        if (argc>=3 && !strcmp(argv[1],"--launch")) { launchNewInstance(); return 2; }
        [NSApplication sharedApplication];
        if (argc==2 && !strcmp(argv[1], "--display")) { printDisplay(); return 0; }
        BOOL noSync = argc==3 && !strcmp(argv[2],"--no-vsync");
        if (argc!=2 && !noSync) {
            fprintf(stderr, "usage: MetalPulse --display | output.csv [--no-vsync]\n");
            return 2;
        }
        FILE *csv = fopen(argv[1], "wx");
        if (!csv) { perror("csv"); return 2; }
        fprintf(csv, "frame,drawable,submitted_s,presented_s,callback_s,callback_unix_ms\n");
        [NSApp setActivationPolicy:NSApplicationActivationPolicyAccessory];
        NSRect screen = NSScreen.mainScreen.visibleFrame;
        NSRect frame = NSMakeRect(NSMinX(screen)+12, NSMinY(screen)+10, 280, 148);
        NSWindow *window = [[NSWindow alloc] initWithContentRect:frame
                          styleMask:NSWindowStyleMaskTitled
                          backing:NSBackingStoreBuffered defer:NO];
        window.title = @"ALTITUDE | Metal QA";
        window.ignoresMouseEvents = YES;
        window.releasedWhenClosed = NO;
        CAMetalLayer *layer = [CAMetalLayer layer];
        layer.device = MTLCreateSystemDefaultDevice();
        if (!layer.device) return 3;
        layer.pixelFormat = MTLPixelFormatBGRA8Unorm;
        layer.framebufferOnly = YES;
        layer.displaySyncEnabled = !noSync;
        layer.contentsScale = window.screen.backingScaleFactor;
        layer.drawableSize = CGSizeMake(frame.size.width * layer.contentsScale, frame.size.height * layer.contentsScale);
        window.contentView.wantsLayer = YES;
        window.contentView.layer = layer;
        [window orderFrontRegardless];
        id<MTLCommandQueue> queue = [layer.device newCommandQueue];
        __block int n=0;
        __block double hold = CACurrentMediaTime() + 0.8;
        [NSTimer scheduledTimerWithTimeInterval:1.0/60 repeats:YES block:^(NSTimer *timer) {
            @autoreleasepool {
                if (CACurrentMediaTime()<hold) return;
                if (n>=300) {
                    [timer invalidate];
                    [window orderOut:nil];
                    [NSApp terminate:nil];
                    return;
                }
                id<CAMetalDrawable> drawable = [layer nextDrawable];
                if (!drawable) return;
                MTLRenderPassDescriptor *pass = [MTLRenderPassDescriptor renderPassDescriptor];
                pass.colorAttachments[0].texture = drawable.texture;
                pass.colorAttachments[0].loadAction = MTLLoadActionClear;
                pass.colorAttachments[0].storeAction = MTLStoreActionStore;
                pass.colorAttachments[0].clearColor = MTLClearColorMake(0.03+0.09*(1+sin(n*0.02)),0.12,0.18+0.08*cos(n*0.026),1);
                id<MTLCommandBuffer> b = [queue commandBuffer];
                [[b renderCommandEncoderWithDescriptor:pass] endEncoding];
                int frameNumber=++n;
                double sent=CACurrentMediaTime();
                [drawable addPresentedHandler:^(id<MTLDrawable> item){
                    double callback = CACurrentMediaTime();
                    double wall = NSDate.date.timeIntervalSince1970 * 1000.0;
                    fprintf(csv, "%d,%lu,%.9f,%.9f,%.9f,%.3f\n", frameNumber,
                            (unsigned long)item.drawableID, sent, item.presentedTime, callback, wall);
                    fflush(csv);
                }];
                [b presentDrawable:drawable];
                [b commit];
                if (n==100) hold=sent+0.125;
                if (n==200) hold=sent+0.240;
                if (n==300) hold=sent+0.50;
            }
        }];
        [NSTimer scheduledTimerWithTimeInterval:15 repeats:NO block:^(NSTimer *timer) { [NSApp terminate:nil]; }];
        [NSApp run];
    }
    return 0;
}
