// swift-tools-version:5.10
import PackageDescription

let package = Package(
    name: "PersonalOSKit",
    platforms: [.iOS(.v17), .macOS(.v14)],
    products: [
        .library(name: "PersonalOSKit", targets: ["PersonalOSKit"]),
    ],
    targets: [
        .target(name: "PersonalOSKit"),
        .testTarget(name: "PersonalOSKitTests", dependencies: ["PersonalOSKit"]),
    ]
)
